# ADR 0009: Trade-offs assumidos na entrega

Status: Aceita, revisável com dado novo.

## Contexto

Algumas escolhas da entrega têm custo conhecido. Esta ADR as registra juntas, com a alternativa que ficou de fora, para que quem avaliar ou evoluir o sistema saiba o que foi decidido e o que não foi medido.

## Decisões e trade-offs

### 1. Linha quente por dia no saldo consolidado

O consolidado grava cada evento em uma linha por dia, com `INSERT ... ON CONFLICT (data) DO UPDATE` em `src/Consolidado.Infrastructure/SaldoRepository.cs` (linhas 20 a 30). Todo lançamento do dia atualiza a mesma linha.

- Consequência: as atualizações de um mesmo dia se serializam no lock da linha. Mais consumidores não aumentam a vazão desse caminho. Isso é raciocínio sobre o lock, não medição com várias instâncias consumidoras.
- Medido: 65 lançamentos por segundo, com 100 caixas e 60 s, sem falha e com saldo fechado ao centavo (`tests/carga/resultado/caixas-ingestao-acima-50.json`).
- Alternativa: contadores particionados por dia, por exemplo várias linhas por dia somadas na leitura, ou uma tabela de eventos com projeção assíncrona. Não foi implementada.

### 2. Limitador e cache por instância

O cache de saldo tem 5 s (`src/Consolidado.Api/Program.cs`, linhas 24 e 25). O limitador é `FixedWindow` com `PermitLimit = 200` por segundo (linha 31). Ambos vivem em cada instância, sem estado compartilhado.

- Consequência: o limite efetivo do serviço é de 200 requisições por segundo multiplicadas pelo número de réplicas (N). Com duas réplicas, o teto teórico fica perto de 400 req/s. O cache também é por instância, então a mesma data pode aparecer com até 5 s de diferença entre réplicas.
- Alternativa: limitador e cache distribuídos, por exemplo em Redis. Não implementados. Ver a melhoria "cache distribuído" no README.

### 3. Migração no startup

Cada serviço aplica as migrações do EF Core ao subir (`Program.cs` do Consolidado, linha 60, e do Lançamentos, equivalente). O pacote é EF Core 10 (`Version="10.*"`).

- Consequência: com réplicas subindo ao mesmo tempo, a aplicação concorrente das migrações depende do comportamento do EF Core. Hipótese não verificada neste projeto: que o EF Core serialize a aplicação. Não há teste de subida concorrente.
- Alternativa: aplicar as migrações em uma etapa de deploy, antes de subir as réplicas, com um bundle de migrações. Não implementada.

### 4. Reprocessador da DLQ com RabbitMQ.Client cru

`POST /admin/dlq/reprocessar` usa `RabbitMQ.Client` diretamente (`src/Consolidado.Infrastructure/ReprocessadorFilaDeErro.cs`). Cada chamada abre uma conexão nova (linha 16). Para cada mensagem, publica na fila principal e depois faz o ack da mensagem da fila de erro (linhas 36 a 43).

- Consequência: publicar e confirmar não são atômicos. Se o processo cair entre a publicação e o ack, a mensagem pode voltar à fila principal e também continuar na fila de erro. Isso é coberto pela idempotência do consumidor (ADR 0008): o segundo recebimento não soma no saldo.
- Consequência: uma conexão por chamada é simples e custa uma conexão a cada reprocessamento. Não é adequada a um uso frequente.
- Consequência: a rota exige o cabeçalho `X-Api-Key` (commit `31a7953`), comparado com hash SHA-256 em tempo fixo. O valor padrão do compose é só para uso local. Sem chave configurada, a rota responde 401.
- Alternativa: um consumidor dedicado à fila de erro, ou reaproveitar a conexão do publicador do MassTransit. Não implementada.

### 5. Domínio referencia o contrato de mensagens

Os projetos `Lancamentos.Domain` (`src/Lancamentos.Domain/Lancamento.cs`) e `Consolidado.Domain` (`src/Consolidado.Domain/Movimento.cs`) referenciam `FluxoCaixa.Contracts` para usar o enum `TipoLancamento`, definido em `src/FluxoCaixa.Contracts/TipoLancamento.cs`.

- Consequência: o domínio depende do projeto de contratos. Uma mudança no enum afeta os dois serviços ao mesmo tempo.
- Motivo: evitar string mágica para o tipo de lançamento, que quebraria em silêncio se os dois lados divergissem.
- Alternativa: mapear o tipo na camada de aplicação, com enum local em cada domínio e conversão explícita. Não implementada.

### 6. Saúde, métricas e escopo local

- Prontidão do Lançamentos: checa só o Postgres (`src/Lancamentos.Api/Program.cs`, linhas 17 a 32). Com o broker parado, o serviço continua pronto, porque aceitar lançamento não depende do RabbitMQ: o evento fica no outbox (ADR 0003). Consequência: um publicador parado com o broker fora não aparece na prontidão. Isso vai para métrica e alerta, não para o healthcheck.
- Prontidão do Consolidado: checa o Postgres e o RabbitMQ. O check do broker é registrado pelo MassTransit com a tag `ready`, sem aparecer em `Program.cs`. Com o broker ou o Postgres parado, responde 503. Consequência aceita: com o broker fora, a leitura de saldo também para, porque o balanceador tira a réplica de circulação. A alternativa seria separar leitura e consumo em processos distintos.
- Nginx sem health check ativo: a versão aberta do nginx não suporta. Uma réplica caída é tirada do balanceamento só depois de uma falha de requisição (`proxy_next_upstream`).
- `/metrics` sem autenticação, nas duas APIs. Limitação local: no gateway, o scrape cai em uma réplica por vez, por round robin. Em produção, o scrape é por réplica, com service discovery.
- O exportador Prometheus é o pacote `OpenTelemetry.Exporter.Prometheus.AspNetCore` na versão `1.22.0-beta.1`, que é beta. Usado por ser o caminho mais curto para expor métricas no formato Prometheus, com o risco de API ainda instável.
- O compose não inclui Prometheus. O `/metrics` fica exposto para um coletor externo; nada coleta essas métricas localmente.
- O `/metrics` também fica público pelos gateways: pelo nginx do Consolidado (porta 8082) e pelo painel (`/api/consolidado/metrics`, porta 8080). Isso é aceitável só em uso local.
- Métricas não vão ao Jaeger: o OTLP leva só traces.

### 7. Chaves de idempotência sem expiração

`Idempotency-Key` é gravada em `chaves_idempotencia`, na mesma transação do lançamento e da publicação no outbox (`src/Lancamentos.Application/RegistrarLancamento.cs`, com `chaves.Adicionar` antes de `unidadeDeTrabalho.SalvarAsync`). A impressão digital do corpo (`src/Lancamentos.Application/Idempotencia.cs`) decide entre devolver o lançamento anterior (mesmo corpo) e responder 422 (corpo diferente).

- Consequência: a tabela cresce com cada chave usada, porque as chaves não expiram. Uma política de expiração fica como melhoria futura no README.
- Consequência: a chave tem escopo global, porque não há identidade de cliente: a chave é a chave primária de `chaves_idempotencia` (`src/Lancamentos.Infrastructure/LancamentosDbContext.cs`, na constante `RestricaoChaveIdempotencia`), e a busca usa só o valor. Dois clientes com a mesma chave colidem, e um deles recebe 422 ou a resposta do outro. Com autenticação, o escopo passaria a ser por cliente.
- Consequência: uma chave reaproveitada depois de muito tempo continua devolvendo o lançamento original. Isso é o comportamento esperado do reenvio, mas significa que a chave não pode ser reutilizada para outra operação.

### 8. Traces só de operação de negócio; varredura do outbox vira métrica

Consultas SQL sem atividade pai não são mais gravadas como trace (`src/Lancamentos.Api/DescartaSqlSemPai.cs`). A varredura periódica do outbox geraria um trace a cada ciclo, sem valor para investigar um lançamento. O estado do outbox passa a ser medido por `outbox_pendentes` e `outbox_idade_mais_antiga_segundos` (`src/Lancamentos.Infrastructure/MetricasDoOutbox.cs`).

- Consequência: o trace de um lançamento mostra só a operação de negócio. Um evento parado aparece na métrica de idade, e não num trace.
- Hipótese não verificada: o ajuste funciona no Jaeger. Testes com exportador em memória o cobrem (`tests/Lancamentos.IntegrationTests/ObservabilidadeDoOutboxTests.cs`); a conferência no Jaeger não foi feita.

## Alternativas descartadas nesta ADR

Cada item acima traz a alternativa que ficou de fora. Nenhuma foi implementada.

## Ganho

- Os custos ficam explícitos, com o código que os produz.
- Os itens medidos e os não medidos ficam separados.

## Consequências

- A revisão desta ADR depende de dado novo: uma medição com várias instâncias consumidoras, uma subida concorrente de réplicas ou uma queda durante o reprocessamento.
