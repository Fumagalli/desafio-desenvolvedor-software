# Fluxo de caixa: lançamentos e saldo consolidado diário

> Status: entrega ponta a ponta executada em 18/12. Ver a seção [Estado da entrega](#estado-da-entrega) para o que foi verificado e com qual evidência.

## Visão geral

Este projeto foi feito para resolver um desafio técnico, com o objetivo de aprendizagem. Um lojista registra créditos e débitos do dia a dia e consulta o saldo consolidado de cada dia.

O sistema é formado pelos serviços de **Lançamentos** e **Consolidado**. Cada um tem processo e banco de dados próprios. O registro de um lançamento não depende da disponibilidade do Consolidado: o lançamento é gravado e o evento correspondente fica registrado no outbox até ser publicado no RabbitMQ. O Consolidado consome esses eventos e mantém uma projeção do saldo por dia.

Decisões técnicas e seus motivos estão em [docs/adr/](docs/adr/). Os requisitos do enunciado e o estado de cada um estão em [docs/checklist.md](docs/checklist.md).

## Estado da entrega

**Verificado**

- Testes unitários e de integração dos dois serviços: aprovados em 18/12 com `dotnet test FluxoCaixa.slnx`. Inclui o teste de publicação sem consumidor, em que o evento fica retido na fila.
- Configuração do Docker Compose válida: `docker compose config` sem erros.
- Fluxo ponta a ponta, executado em 18/12 às 11h15:
  - `POST /lancamentos` com crédito e débito respondeu `201 Created`.
  - `GET /saldos/2026-12-17` devolveu saldo 149,75, conferido de novo na leitura de 18/12.
  - Valor negativo respondeu `400` com ProblemDetails. Dia sem lançamento respondeu `200` com saldo zero.
- RNF1, executado em 18/12: com o `consolidado-api` parado, os `POST` responderam `201`. Ao subir o Consolidado, o saldo convergiu.
- RNF2 na leitura, medido em 18/12 com a stack estável, a 50 req/s por 60 s e 3001 requisições em cada cenário: uma data (com cache) teve 0,00% de falha e p95 de 1,17 ms; datas variadas (consulta ao banco) tiveram 0,00% de falha e p95 de 3,61 ms.
- Swagger UI das duas APIs responde 200 no compose (commit `08bfabf`).
- Ingestão acima de 50 eventos por segundo, medida: 65 lançamentos por segundo, com 100 caixas e 60 s, 4.027 lançamentos, 0 falhas no POST e p95 de 13,48 ms (`tests/carga/resultado/caixas-ingestao-acima-50.json`). O saldo consolidado fechou ao centavo, 479.580,42, 0 s depois do fim da carga, conforme a mensagem do commit `0c58088`. Consumo e consolidação acompanharam acima de 50/s. A escada de lojas (ver [Autoscaling](#autoscaling)) prova POSTs a até 200/s, sem conferência de saldo.
- Verificação em ambiente limpo, em 18/12, no commit `967003a`: build sem cache, subida com volumes novos, roteiro de uso e testes. Ver [Verificação em ambiente limpo](#verificação-em-ambiente-limpo).
- Repositório público em https://github.com/Fumagalli/desafio-desenvolvedor-software, com leitura sem credencial conferida em 21/12.

**Pendências**

- Workflow de CI incluído (`.github/workflows/ci.yml`); execução no Actions não verificada.

**Entregas adicionais**

- Painel de saldo: entregue (commit `ee64017`), em `http://localhost:8080`. Detalhes em [Painel de saldo](#painel-de-saldo).
- Observabilidade com OpenTelemetry: entregue, com trace ponta a ponta versionado em `tests/observabilidade/trace-post-lancamento.json`. Detalhes em [Observabilidade com OpenTelemetry](#observabilidade-com-opentelemetry).
- Reprocessamento da fila de erro: entregue e provado de ponta a ponta. A mensagem que falhou entra no saldo uma única vez depois do reprocessamento. Detalhes em [Reprocessamento da fila de erro](#reprocessamento-da-fila-de-erro).
- Duas réplicas do Consolidado atrás de nginx: entregues (commit `ee64017`). Com a mesma queda, 23,58% de falha com uma instância e 0,00% com duas réplicas. Detalhes em [RNF2](#requisitos-não-funcionais).

**Melhorias futuras** (não fazem parte da entrega): ver a seção própria no fim deste documento.

## Arquitetura

### Contêineres

```mermaid
C4Container
    title Fluxo de caixa: contêineres

    Person(lojista, "Lojista", "Registra lançamentos e consulta o saldo diário")

    System_Boundary(fluxo, "Fluxo de caixa") {
        Container(api_lanc, "API de Lançamentos", "ASP.NET Core (.NET 10)", "Registra e consulta lançamentos")
        ContainerDb(db_lanc, "Banco de Lançamentos", "PostgreSQL", "Lançamentos e outbox")
        Container(worker, "Publicador do outbox", "MassTransit", "Publica eventos pendentes no broker")
        ContainerQueue(broker, "Broker de mensagens", "RabbitMQ", "Fila de eventos de lançamento")
        Container(consolidado, "Consolidado", "ASP.NET Core (.NET 10)", "Consome eventos e serve o saldo diário")
        ContainerDb(db_cons, "Banco do Consolidado", "PostgreSQL", "Projeção do saldo por dia")
    }

    Rel(lojista, api_lanc, "Registra e consulta lançamentos", "HTTP/JSON")
    Rel(api_lanc, db_lanc, "Grava lançamento e outbox na mesma transação")
    Rel(worker, db_lanc, "Lê outbox pendente")
    Rel(worker, broker, "Publica evento de lançamento")
    Rel(broker, consolidado, "Entrega evento de lançamento")
    Rel(consolidado, db_cons, "Atualiza saldo do dia")
    Rel(lojista, consolidado, "Consulta saldo diário", "HTTP/JSON")
```

### Fluxo de lançamento

```mermaid
flowchart LR
    A["POST /lancamentos"] --> B["Validação de domínio"]
    B --> C[("Lançamento + outbox<br/>mesma transação")]
    C --> D["Publicador do outbox"]
    D --> E["RabbitMQ"]
    E --> F["Consumidor do Consolidado"]
    F --> G[("Upsert do saldo do dia<br/>+ mensagem processada")]
```

Se o Consolidado estiver fora do ar, as mensagens permanecem na fila e o registro de lançamentos continua disponível. A descrição completa está na [ADR 0003](docs/adr/0003-rabbitmq-masstransit-outbox.md).

### Coreografia, sem saga

É coreografia orientada a eventos, sem orquestrador. O Lançamentos publica o fato `LancamentoRegistrado` e o Consolidado reage sozinho: nenhum dos dois conhece o outro, só o evento.

Não é saga. A transação de negócio termina num único serviço: o lançamento e o evento são gravados juntos pelo outbox, e o 201 significa registrado. O Consolidado não recusa por regra de negócio, porque é projeção de leitura e o saldo pode ser negativo (`SaldoDiario.Saldo` é a diferença entre créditos e débitos, sem validação). Ele só rejeita evento malformado, como valor não positivo ou tipo desconhecido, que não sai do Lançamentos com a validação atual. Falha técnica é tratada com retentativa, fila de erro e reprocessamento, ou seja, consistência eventual. Não há compensação automática: o estorno (`POST /lancamentos/{id}/estorno`) é um novo lançamento, pedido por quem usa a API, e não uma reação do sistema a uma falha.

Viraria saga quando uma regra envolvesse outro serviço que pode dizer "não", como limite de crédito num serviço separado ou emissão de NFC-e rejeitável pela SEFAZ. O lançamento ficaria pendente, e uma recusa dispararia compensações, coreografadas ou orquestradas; o MassTransit oferece máquinas de estado para isso. Nesta versão, nenhum desses casos existe.

## Pré-requisitos

- Docker com Docker Compose. Verificado com Docker 29 e Docker Compose v5. É o único pré-requisito para subir a aplicação.
- .NET SDK 10.0.405, fixado em `global.json` (ver [ADR 0001](docs/adr/0001-dotnet-10.md)), só para rodar os testes fora do contêiner.

## Como rodar

Subir toda a stack, com as imagens reconstruídas, em segundo plano:

```bash
docker compose up -d --build
```

Portas expostas no host, conforme `docker-compose.yml`. Os bancos PostgreSQL não publicam porta no host; eles são acessados só pelos serviços da stack.

| Serviço | Endereço | Observação |
| --- | --- | --- |
| API de Lançamentos | `http://localhost:8081` | |
| API do Consolidado | `http://localhost:8082` | balanceada entre duas réplicas por nginx |
| Painel de saldo | `http://localhost:8080` | interface em Blazor WebAssembly |
| Jaeger (traces) | `http://localhost:16686` | |
| RabbitMQ (AMQP) | `localhost:5672` | |
| Painel do RabbitMQ | `http://localhost:15672` | usuário `fluxocaixa`, senha `fluxocaixa-local`, definidos por `RABBITMQ_USER` e `RABBITMQ_PASS` |

As portas publicadas respondem só em `127.0.0.1`: a stack não é acessível a partir de outros computadores da rede. As credenciais do broker são de desenvolvimento local e estão no `docker-compose.yml`; o usuário `guest` padrão do RabbitMQ não é usado. A rota de administração `POST /admin/dlq/reprocessar` exige o cabeçalho `X-Api-Key`. O valor vem da variável `ADMIN_API_KEY`, que entra no serviço como `Admin__ApiKey`, com o padrão `chave-local-desafio`, só para uso local. Sem chave configurada, a rota responde 401.

Rodar a suíte rápida, de testes unitários e de integração, na raiz do repositório:

```bash
dotnet test FluxoCaixa.slnx --filter "Category!=E2E"
```

Requer Docker em execução: os testes de integração sobem PostgreSQL e RabbitMQ via Testcontainers.

### E2E automatizado

O projeto `tests/E2E` sobe a stack do compose com um nome de projeto único por execução, faz POST de crédito e de débito, confere o saldo por polling e roda o cenário com o consolidado parado: o lançamento é aceito, e o saldo converge depois que o serviço volta.

Requer Docker Compose 2.24 ou mais recente, por causa do `!override` em `tests/E2E/docker-compose.e2e.yml`. A primeira execução constrói as imagens e leva alguns minutos.

```bash
dotnet test tests/E2E
```

Rodar o teste de carga, com a API do Consolidado no ar. O resultado vai para `tests/carga/resultado/resumo.json`:

```bash
docker compose --profile carga run --rm k6
```

O smoke do CI, `tests/carga/smoke-ci.js`, roda 30 s com 20 req/s de leitura e 5 lançamentos/s, com limiares folgados, como sinal de regressão e não como medição de capacidade. Executado localmente em 18/12, contra o commit `967003a`: 750 requisições a 25/s, 0 falhas, p95 de 13,57 ms, com os dois limiares aprovados e os checks de 201 e 200 em 100%. O job do Actions não foi verificado.

Verificação de fechamento, em 18/12, numa stack subida do zero (clone limpo, `build --no-cache --pull`) no commit `1d4bbd1`, cujo código difere do publicado só no acento de uma mensagem: o teste dos caixas (`tests/carga/caixas.js`, 20 caixas por 60 s) fez 1791 requisições, sem falha, com p95 de 5,85 ms em todas as requisições e de 7,13 ms no lançamento, e o saldo consolidado do dia bateu com a soma dos lançamentos aceitos (créditos 182.250,83 e débitos 120.133,55); resumo em `tests/carga/resultado/caixas-fechamento-1d4bbd1.json`. O painel foi verificado com Playwright (`tests/navegador/`): teto recusado sem enviar, `origem` "painel" no POST e descrição com HTML exibida como texto, sem execução; saída em `tests/navegador/resultado/`. A virada da meia-noite foi verificada em 21/12 no navegador, sem simular relógio, em fusos onde ela aconteceu durante o teste (`tests/navegador/meia-noite.mjs`). A primeira execução achou um defeito: o campo de data continuava no dia anterior, e o lançamento saía com o dia novo. Depois da correção, as quatro verificações passaram; as duas saídas estão em `tests/navegador/resultado/`, e uma terceira é do modo rápido, com relógio simulado.

## Verificação em ambiente limpo

Validação feita em 18/12, em máquina do zero, a partir de um `git clone` limpo do commit `967003a`:

1. `docker compose build --no-cache --pull`: concluído em 4 min 10 s, sem erros.
2. `docker compose up -d`, com volumes novos.
3. Roteiro de uso, com as saídas:
   - `POST /lancamentos` com `Idempotency-Key: a1`: 201; o mesmo envio de novo: 201, sem novo lançamento; `a1` com outro corpo: 422.
   - Débito: 201. Valor negativo: 400.
   - Saldo de 2027-05-20: créditos 200.00, débitos 50.25, saldo 149.75, igual pela API e pelo painel.
   - `GET /admin/reconciliacao/2027-05-20` sem chave: 401. Com `X-Api-Key: chave-local-desafio`: `situacao` `ok`, com 200.00, 50.25 e 149.75 nos dois lados.
   - Esta medição é anterior ao commit `d0e712a`. Hoje, 2027-05-20 fica além do limite de 1 dia à frente da janela de datas, e um `POST /lancamentos` com essa data responde 400; o roteiro não se repete com ela.
   - `POST /admin/dlq/reprocessar` sem chave: 401.
   - `/health/live` e `/health/ready` respondem 200 nas duas APIs. `/metrics` responde 200. Swagger responde 200 nas duas APIs. O painel responde 200.
4. Testes: `dotnet test FluxoCaixa.slnx` na raiz de um git clone limpo do commit `967003a`, com o Docker ativo (Testcontainers e E2E). Resultado verificado pela revisão: 81 de 81 aprovados, saída 0. Por projeto: Lancamentos.Domain.Tests 14, Lancamentos.Application.Tests 2, Consolidado.Tests 5, Painel.Tests 19, Lancamentos.IntegrationTests 13, Consolidado.IntegrationTests 26 e E2E 2.

Alternativa, em um contêiner do SDK. No Git Bash, o comando foi:

```bash
MSYS_NO_PATHCONV=1 docker run --rm -v "<pasta-do-clone>":/src -w /src -v /var/run/docker.sock:/var/run/docker.sock -e TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal mcr.microsoft.com/dotnet/sdk:10.0 dotnet test FluxoCaixa.slnx
```

Esse modo foi validado em 18/12, às 12h31, antes do E2E, com 32 testes. O projeto E2E precisa do `docker compose`, que não está no contêiner do SDK, e não foi verificado nesse modo.

A variável `TESTCONTAINERS_HOST_OVERRIDE` é necessária no Docker Desktop. Em Linux, a hipótese é que funcione sem ela; isso não foi verificado.

## Endpoints

### Lançamentos

Contrato: `POST /lancamentos` recebe `tipo` (`Credito` ou `Debito`), `valor` (decimal positivo, com no máximo 2 casas), `data` (`AAAA-MM-DD`), `descricao` (opcional, até 200 caracteres, sem caracteres de controle nem de formatação Unicode, categoria Cf: U+202E, que inverte o texto, e U+200B, invisível; a exceção é U+200D, que compõe emojis, e bandeiras de subdivisão, como a da Inglaterra, são recusadas por usar caracteres de tag) e `origem` (opcional, identificador de canal: letras minúsculas sem acento, dígitos e hífen, até 50 caracteres, sem começar por hífen; por exemplo `caixa`).

Evento `LancamentoRegistrado` (`src/FluxoCaixa.Contracts/LancamentoRegistrado.cs`): `LancamentoId`, `Data`, `Tipo`, `Valor`, `RegistradoEm` e `Origem`. `Origem` é opcional e aditiva: quem consome o evento sem esse campo continua funcionando. A descrição não é publicada no evento.

Registrar um crédito:

```bash
curl -i -X POST http://localhost:8081/lancamentos \
  -H "Content-Type: application/json" \
  -d '{"tipo":"Credito","valor":200,"data":"2026-12-17","descricao":"venda"}'
```

Registrar um débito:

```bash
curl -i -X POST http://localhost:8081/lancamentos \
  -H "Content-Type: application/json" \
  -d '{"tipo":"Debito","valor":50.25,"data":"2026-12-17"}'
```

Resposta esperada em ambos: `201 Created`, com o cabeçalho `Location: /lancamentos/{id}` e o corpo `{"id", "tipo", "valor", "data", "descricao", "origem", "criadoEm", "estornoDe"}`. `estornoDe` é nulo em lançamento comum.

Valor inválido, por exemplo negativo, responde `400` com ProblemDetails:

```bash
curl -i -X POST http://localhost:8081/lancamentos \
  -H "Content-Type: application/json" \
  -d '{"tipo":"Credito","valor":-10,"data":"2026-12-17"}'
```

Reenvio sem duplicar, com o cabeçalho opcional `Idempotency-Key` (até 200 caracteres): mesma chave e mesmo corpo devolvem `201` com o mesmo `Location`, sem criar novo lançamento. Mesma chave com corpo diferente responde `422`. Chave com mais de 200 caracteres responde `400`.

```bash
curl -i -X POST http://localhost:8081/lancamentos \
  -H "Content-Type: application/json" \
  -H "Idempotency-Key: a1" \
  -d '{"tipo":"Credito","valor":10,"data":"2026-12-17"}'
```

A chave é gravada na tabela `chaves_idempotencia`, na mesma transação do lançamento e da publicação no outbox. O teste de concorrência em `tests/Lancamentos.IntegrationTests/IdempotenciaTests.cs` envia 20 requisições simultâneas com a mesma chave e confere que criam um lançamento e um evento. As chaves não expiram. Na verificação de 18/12, no commit `967003a`, o roteiro usou a chave `a1`: 201, 201 no reenvio com o mesmo corpo, e 422 com corpo diferente (ver [Verificação em ambiente limpo](#verificação-em-ambiente-limpo)).

Estornar um lançamento, sem corpo, com o `id` devolvido no registro:

```bash
curl -i -X POST http://localhost:8081/lancamentos/{id}/estorno
```

O estorno é um lançamento novo, de tipo oposto, com o mesmo valor e a mesma data do original, que não muda. A primeira chamada responde `201`; repetir responde `200` com o mesmo estorno, sem criar outro. Lançamento inexistente responde `404`, e estornar um estorno responde `422`. O saldo volta ao valor anterior, mas os totais de crédito e de débito do dia passam a incluir os dois lançamentos. As regras e os motivos estão na [ADR 0010](docs/adr/0010-correcao-de-lancamentos-e-dias-passados.md).

Consultar um lançamento pelo identificador:

```bash
curl -i http://localhost:8081/lancamentos/{id}
```

Totais de uma data, sem chave, como a listagem: `GET /lancamentos/totais?data=AAAA-MM-DD` devolve `data`, `totalCreditos` e `totalDebitos`. É a fonte que a reconciliação do Consolidado consulta.

```bash
curl "http://localhost:8081/lancamentos/totais?data=2026-12-17"
```

Listar os lançamentos de uma data, paginados (`tamanho` vai de 1 a 200):

```bash
curl "http://localhost:8081/lancamentos?data=2026-12-17&pagina=1&tamanho=50"
```

Verificar se o serviço está ativo:

```bash
curl -i http://localhost:8081/health
```

Os exemplos foram executados em 18/12 às 11h15. Os `POST` gravam lançamentos no ambiente local.

### Consolidado

`GET /saldos/{data}` devolve o saldo consolidado do dia. Dia sem movimento devolve saldo zero.

```bash
curl -i http://localhost:8082/saldos/2026-12-17
```

Resposta executada em 18/12:

```json
{"data":"2026-12-17","totalCreditos":200.00,"totalDebitos":50.25,"saldo":149.75}
```

Reconciliação, rota administrativa com o cabeçalho `X-Api-Key`: compara o saldo consolidado do dia com os totais de `GET /lancamentos/totais` do serviço de Lançamentos. A resposta traz `situacao`, que é `ok` quando créditos e débitos batem e `divergente` quando não batem, e os créditos, débitos e saldo dos dois lados, em `consolidado` e `lancamentos`. Sem chave, responde 401. Se o serviço de Lançamentos não responder, responde 502.

```bash
curl -i http://localhost:8082/admin/reconciliacao/2026-12-17 -H "X-Api-Key: chave-local-desafio"
```

Logo depois de um lançamento, a reconciliação pode acusar `divergente` até o evento ser consumido. Executado na verificação de 18/12, no commit `967003a`: `situacao` `ok`, com 200.00, 50.25 e 149.75 nos dois lados. A variável `Lancamentos__Url`, no compose, aponta o Consolidado para o serviço de Lançamentos. Os testes estão em `tests/Consolidado.IntegrationTests/ReconciliacaoTests.cs`.

## Consumindo a API

- Erros seguem ProblemDetails (RFC 9457). A resposta traz `traceId`, adicionado pelo `AddProblemDetails` do framework; nenhum teste deste repositório confere esse campo. Todo 400 traz `errors`, um mapa do nome do campo para as mensagens. Erros de regra de negócio vêm de `src/Lancamentos.Api/DomainExceptionHandler.cs`; corpo ou parâmetro que não desserializa, inclusive JSON malformado, vem de `src/Lancamentos.Api/EntradaInvalidaHandler.cs`, no commit `235d738`, com o campo `corpo` quando não há campo identificável. Sem `Content-Type: application/json`, a resposta é 415, sem `errors`.
- Datas: `data` é `AAAA-MM-DD`. `criadoEm` é `DateTimeOffset`, em ISO 8601 com o offset. `tipo` é texto, `Credito` ou `Debito` (`JsonStringEnumConverter` em `src/Lancamentos.Api/Program.cs`).
- Valores monetários são números JSON com até 2 casas. O servidor não arredonda: valor com mais de 2 casas responde 400. Um cliente JavaScript deve somar em centavos inteiros, ou usar uma biblioteca decimal, porque o ponto flutuante não representa valores como 0,1 e 0,2 exatamente. Exibir o valor não tem esse problema.
- Paginação de `GET /lancamentos?data=`: a resposta traz `X-Total-Count`, com o total de lançamentos da data somando todas as páginas, e `Link`, com as páginas vizinhas como referência relativa (RFC 8288), por exemplo `<?data=2026-12-18&pagina=2&tamanho=50>; rel="next"`. `rel="prev"` aparece a partir da página 2, e `Link` some quando há uma página só. `pagina` menor que 1 responde 400, e `tamanho` fora de 1 a 200 também responde 400, com `errors` por campo (`src/Lancamentos.Api/LancamentoEndpoints.cs`, commits `58dd352` e `1d4bbd1`). Uma página além do fim responde 200 com lista vazia.
- Dia sem movimento devolve 200 com saldo zero, não 404. Essa é a decisão do projeto: saldo de dia sem lançamento é zero (`src/Consolidado.Api/Program.cs`, linha 60).

## Documentação da API

As duas APIs expõem OpenAPI nativo do .NET 10 com Swagger UI:

- Lançamentos: `http://localhost:8081/swagger`
- Consolidado: `http://localhost:8082/swagger`

A especificação fica em `/openapi/v1.json` de cada serviço. O esquema `X-Api-Key` aparece no Swagger do Consolidado, com o botão Authorize, para as rotas administrativas.

O Swagger UI está exposto também em Production, de propósito, para facilitar a avaliação desta entrega. Em produção real ele deve ser desligado ou protegido.

## Painel, observabilidade e administração

### Saúde e métricas

Cada API expõe:

| Endpoint | Lançamentos | Consolidado |
| --- | --- | --- |
| `/health` | 200 enquanto o processo responde | 200 enquanto o processo responde |
| `/health/live` | processo de pé, sem checar dependências | processo de pé, sem checar dependências |
| `/health/ready` | Postgres | Postgres e RabbitMQ |
| `/metrics` | métricas HTTP, HttpClient e de runtime, em formato Prometheus | o mesmo |

O healthcheck do compose usa `/health/ready`. Com o RabbitMQ parado, o `ready` do Lançamentos continua em 200, porque aceitar um lançamento não depende do broker: o evento fica no outbox (RNF1). O `ready` do Consolidado responde 503, porque consumir é a função dele. Consequência aceita: com o broker fora, a leitura de saldo também para, porque o balanceador tira a réplica de circulação. A alternativa seria separar leitura e consumo em processos distintos. Os testes `tests/Lancamentos.IntegrationTests/ProntidaoTests.cs` e `tests/Consolidado.IntegrationTests/ProntidaoTests.cs` cobrem esses casos.

O healthcheck do RabbitMQ no compose usa `rabbitmq-diagnostics check_port_connectivity`, e não `ping`. Medido num broker isolado, o `ping` respondia em 27,3 s, mas a porta AMQP só abria em 58,2 s. As APIs, liberadas pelo `ping`, começavam antes do AMQP estar pronto e caíam no backoff do MassTransit, o que atrasava o primeiro evento. Com a checagem da porta, em 5 subidas, houve 0 falhas de conexão; antes da mudança, 2 em 5. O atraso de 34,4 s no primeiro evento, medido num trace de 18/12 entre o `send` no Lançamentos (+2,80 s) e o `receive` no Consolidado (+37,2 s), não foi reproduzido nas medições seguintes. O trace não foi persistido: o Jaeger guarda em memória e a stack foi recriada. A janela entre o `ping` e a porta aberta é a causa provável, e não foi verificada de ponta a ponta.

O Lançamentos expõe duas métricas do outbox no `/metrics`: `outbox_pendentes`, o número de mensagens ainda não entregues ao broker, e `outbox_idade_mais_antiga_segundos`, a idade da mensagem pendente mais antiga. A segunda é a que acusa evento parado. Um limiar de alerta para essa idade não foi calibrado; ele deve partir do valor observado em operação. O AddMeter do MassTransit está nas duas APIs. Os traces de consulta SQL sem atividade pai deixaram de ser gravados: a varredura do outbox não gera trace. Esse ajuste foi testado com um exportador em memória e ainda não foi conferido no Jaeger.

O nginx do gateway não faz health check ativo, porque a versão aberta não suporta. Uma réplica caída sai do balanceamento só quando uma requisição falha, pela diretiva `proxy_next_upstream`.

O endpoint `/metrics` não tem autenticação na API, por isso o nginx o nega com 403 no gateway (porta 8082) e no proxy do painel; ele responde só dentro da rede do compose e na porta direta do Lançamentos (8081, em localhost). Em produção, o scrape seria por réplica, com service discovery. O exportador Prometheus é o pacote `OpenTelemetry.Exporter.Prometheus.AspNetCore` na versão `1.22.0-beta.1`, que ainda é beta. O compose não inclui Prometheus: o `/metrics` fica exposto para um coletor externo, e nada coleta essas métricas localmente. O `/metrics` também fica público pelos gateways: pelo nginx do Consolidado, na porta 8082, e pelo painel, em `/api/consolidado/metrics`, na porta 8080. Isso é aceitável só em uso local.

### Painel de saldo

Painel em Blazor WebAssembly, servido em `http://localhost:8080`. A tela inicial mostra, para o dia escolhido, o saldo do dia (crédito, débito e saldo), a lista de lançamentos e um formulário para registrar um novo lançamento. O painel chama as APIs pelo próprio contêiner, em `/api/lancamentos/` e `/api/consolidado/`.

A lista mostra 50 lançamentos por página, com o texto "Mostrando X–Y de N" numa região `aria-live` e os botões Anterior e Próxima. Os botões são calculados pelo `X-Total-Count` da API; o painel não lê o `Link`. Ao atualizar, a página atual se mantém; ao trocar de dia, a lista volta à página 1. A paginação é verificada no navegador por `tests/navegador/`, com a variável `DIA_CHEIO`, que aponta uma data com mais de 50 lançamentos (commit `0dbfb9f`).

Se o saldo estiver indisponível, o painel informa que o registro de lançamentos não depende dele.

Status: entregue (commit `ee64017`). A porta `8080` respondeu 200 na verificação de 18/12, com o build do commit `173cec6`.

### Observabilidade com OpenTelemetry

As duas APIs exportam traces por OTLP para o Jaeger, em `http://localhost:16686`. As métricas não vão ao Jaeger: ficam no endpoint `/metrics` de cada API, descrito em [Saúde e métricas](#saúde-e-métricas).

O trace esperado do registro de um lançamento vai do `POST /lancamentos` até a gravação no outbox, a publicação no RabbitMQ e o consumo pelo Consolidado.

Status: entregue. O trace de um POST está em `tests/observabilidade/trace-post-lancamento.json` (traceID `3aeebb3399a14ea0254b4a732950d077`, 9 spans: 5 de `lancamentos-api` e 4 de `consolidado-api`), no commit `e81bf61`. A cadeia vai de `POST /lancamentos` até o processamento no consumidor do Consolidado, passando pelo outbox e pelo RabbitMQ.

### Reprocessamento da fila de erro

`POST /admin/dlq/reprocessar`, no Consolidado, devolve para a fila do consumidor as mensagens que estavam na fila de erro. A resposta é `{"movidas": N}`, com o número de mensagens movidas.

```bash
curl -i -X POST http://localhost:8082/admin/dlq/reprocessar -H "X-Api-Key: chave-local-desafio"
```

Dois testes de integração cobrem a rota. `ReprocessamentoFilaDeErroTests` prova a movimentação: as mensagens saem da fila de erro e voltam para a fila principal. `ReprocessamentoConsolidaSaldoTests` prova a consolidação de ponta a ponta: a tabela de saldo fica indisponível, a mensagem cai na fila de erro, a tabela volta, o reprocessamento devolve 1, o saldo passa a 10,00, o reenvio do mesmo evento não soma e a fila de erro fica zerada.

A rota exige o cabeçalho `X-Api-Key`. Sem o cabeçalho, ou com valor errado, responde 401. Sem chave configurada, também responde 401. O valor vem de `ADMIN_API_KEY` no compose, com o padrão `chave-local-desafio`, só para uso local. Em uso real, a chave deve vir de um cofre de segredos, e a rota deve ter autenticação de verdade ou ser desligada.

## Requisitos não funcionais

**Operação mesmo com falha do consolidado (RNF1).** O registro de lançamentos grava no próprio banco e publica o evento pelo outbox. Não há chamada síncrona ao Consolidado no caminho de escrita. Detalhes na [ADR 0002](docs/adr/0002-dois-servicos-banco-por-servico.md) e na [ADR 0003](docs/adr/0003-rabbitmq-masstransit-outbox.md).

Executado em 18/12: com o `consolidado-api` parado, os `POST` responderam `201`, e ao subir o saldo convergiu. Roteiro para repetir:

```bash
docker compose up -d --build
docker compose stop consolidado-api
curl -i -X POST http://localhost:8081/lancamentos -H "Content-Type: application/json" \
  -d '{"tipo":"Debito","valor":10.00,"data":"2026-12-17","descricao":"teste RNF1"}'
docker compose start consolidado-api
curl -i http://localhost:8082/saldos/2026-12-17
```

**Volume de 50 por segundo com perda máxima de 5% (RNF2).** Os 5% de tolerância valem só para requisições HTTP de leitura do saldo a 50 req/s. Eventos de ingestão têm perda zero, com fila, retry e fila de mensagens mortas (DLQ). O saldo é lido de uma projeção pré-calculada, com OutputCache de 5 segundos e limitador de 200 req/s com fila. O 429 do limitador é contabilizado como perda acima da capacidade. A ingestão é idempotente por `INSERT ... ON CONFLICT (lancamento_id) DO NOTHING` (ADR 0008). Detalhes na [ADR 0004](docs/adr/0004-consolidado-projecao-e-cache.md).

O script `tests/carga/saldo-50rps.js` aplica os limiares `http_req_failed < 0.05` e `p(95) < 500 ms` a 50 req/s durante 60 segundos, consultando uma data.

Resultados medidos em 18/12 com a stack estável (commit `9e9c8ec`), a 50 req/s por 60 s, 3001 requisições em cada cenário:

| Cenário | Falha HTTP (`http_req_failed`) | Latência p95 (`http_req_duration`) | Resumo |
| --- | --- | --- | --- |
| Uma data, com OutputCache de 5 s | 0,00% | 1,17 ms | `tests/carga/resultado/resumo.json` |
| Datas variadas, consulta ao banco | 0,00% | 3,61 ms | `tests/carga/resultado/resumo-datas-variadas.json` |

Os dois cenários ficam abaixo dos limiares do script (`http_req_failed < 0,05` e p95 abaixo de 500 ms). O cenário de uma data exercita o caminho com cache, que faz parte do desenho. O de datas variadas exercita a consulta ao banco.

Teste de queda (`tests/carga/queda.sh`): 50 req/s com datas variadas, e uma instância do Consolidado derrubada de forma abrupta com `docker kill` por 5 segundos. Com uma instância, a falha foi de 23,58% (700 de 2969 requisições, com respostas 5xx do nginx) e o p95 foi de cerca de 1 s. Com duas réplicas atrás de nginx, a falha foi de 0,00% (0 de 3000) e o p95 foi de 4,16 ms. Resumos em `tests/carga/resultado/resumo-queda-1-instancia.json` e `tests/carga/resultado/resumo-queda-2-replicas.json`.

Os 700 erros a 50 req/s equivalem a cerca de 14 s de falha, quase três vezes a queda de 5 s. A causa provável é o tempo para religar a instância, incluindo subida e migração. Essa é a hipótese que motiva as réplicas. O tempo de religar não foi medido separadamente.

Existem dois caminhos até o Consolidado: o gateway em `http://localhost:8082` e o nginx do painel em `http://localhost:8080/api/consolidado/`. Os dois tentam outra réplica em caso de erro ou timeout.

Para reproduzir, rodar `tests/carga/queda.sh <replicas> <arquivo-de-resumo>` em Git Bash, WSL ou Linux, não em PowerShell. O script faz uma pré-checagem e recusa medir se a quantidade de réplicas ou o `/health` não estiverem como esperado.

A ingestão acima de 50 eventos por segundo foi medida a 65 lançamentos por segundo, sem falha no POST e com saldo fechado ao centavo (ver [Estado da entrega](#estado-da-entrega)).

## Capacidade e quando escalar

### Leitura

Medição de leitura com datas variadas: 365 datas de 2026 sorteadas ao acaso, o que reduz o acerto do cache de 5 s. A fração das requisições que chega ao banco não foi medida. Duas réplicas do Consolidado atrás de nginx, 30 s por patamar, com o gerador de carga na mesma máquina. Resultados em `tests/carga/resultado/capacidade-<rate>.json`, no commit `752230d`.

| req/s | requisições | falha | p95 | tipo de falha |
| --- | --- | --- | --- | --- |
| 100 | 2986 | 0,00% | 4,63 ms | - |
| 150 | 4501 | 0,00% | 3,58 ms | - |
| 200 | 6001 | 0,00% | 3,16 ms | - |
| 300 | 9001 | 0,00% | 3,17 ms | - |
| 400 | 11819 | 2,35% | 458,43 ms | 429 |
| 600 | 17789 | 34,39% | 669,06 ms | 429 |

Acima de 300 req/s, o gerador de carga local descartou iterações: 182 em 400 req/s e 212 em 600 req/s (15 já em 100 req/s). A taxa real ficou em 389 e 593 req/s, abaixo do alvo nominal. Por isso a falha de 400 e 600 req/s mede o que o gerador conseguiu enviar, não a taxa pedida.

As falhas em 400 e 600 req/s são todas 429: os checks `status 429` dos arquivos batem com o número de falhas, e não há 5xx nem resposta vazia.

A meta do desafio é 50 req/s. Até 300 req/s não houve falha, e o p95 ficou abaixo de 5 ms. Acima disso, o sistema devolve 429 de propósito, em vez de degradar para todas as requisições.

O teto vem do limitador configurado por instância: 200 requisições por segundo, com fila de 100 (`src/Consolidado.Api/Program.cs`, linhas 41 a 50). Com duas réplicas, o teto teórico fica perto de 400 req/s, e a falha começa nessa faixa. Esse teto é do limitador, não de um limite de hardware medido: a CPU não foi registrada nesta medição.

Quando escalar:

1. Horizontal: mais réplicas, com `docker compose up -d --scale consolidado-api=N`. O teto sobe com o número de réplicas, na ordem de 200 req/s por réplica, porque o cache e o limitador são locais a cada instância.
2. Ajustar o limite do limitador só com medição de CPU e do pool de conexões do Postgres.
3. Vertical, se o Postgres do Consolidado virar o gargalo. A leitura é por chave primária. A fração de requisições que chega ao banco com datas variadas não foi medida.

Para reproduzir um patamar:

```bash
docker compose --profile carga run --rm --no-deps -e DATAS_VARIADAS=1 -e RATE=400 -e DURACAO=30s -e MAX_VUS=400 k6 \
  run --summary-export=/scripts/resultado/capacidade-400.json /scripts/saldo-50rps.js
```

Ressalva: a medição foi feita numa máquina de desenvolvimento, com o gerador de carga no mesmo host. Produção pede medição no ambiente-alvo.

### Jornada de caixas, escrita e consistência

Cada usuário virtual é um caixa: lança um crédito (60% das vezes) ou um débito, de valor aleatório, lista o dia e consulta o saldo, com pausa de 1 a 3 s entre as ações. Duas réplicas do Consolidado atrás de nginx, com a `lancamentos-api` de pé. No fim, o script confere se o saldo consolidado do dia é igual à soma, em centavos, dos lançamentos que receberam 201. Scripts `tests/carga/caixas.js` e `tests/carga/caixas.sh`, para rodar em Git Bash, WSL ou Linux. Todas as medições são posteriores à correção do outbox (commit `22e1288`).

| cenário | pausa | duração | lançamentos | taxa (k6) | falha do POST | p95 do POST | saldo conferido |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 20 caixas | 1-3 s | 45 s | 452 | 9,5/s | 0,00% | 6,88 ms | 37.551,86 |
| 50 caixas | 1-3 s | 45 s | 1142 | 23,9/s | 0,00% | 8,98 ms | 137.325,00 |
| 100 caixas | 1-3 s | 45 s | 2290 | 48,0/s | 0,00% | 24,54 ms | 282.890,34 |
| pico de hipermercado, 40 caixas | 90-150 s | 180 s | 45 | 0,2/s | 0,00% | 200,03 ms | 17.342,17 |

O saldo conferido é a soma dos lançamentos aceitos, recalculada a partir dos contadores de centavos dos arquivos `tests/carga/resultado/caixas-*.json`: os quatro cenários fecham ao centavo. O script também confere o saldo do consolidado contra essa soma; o tempo que levou para fechar foi de 0 a 1 s, pelo registro do script, que não está versionado.

O cenário de pico representa a estimativa de um hipermercado, e não a taxa máxima. O p95 de POST do pico é mais alto que nos demais, por haver poucas requisições e conexões frias; essa explicação é hipótese não verificada. Ainda assim, o pico ficou abaixo do limiar de 500 ms do script.

Ingestão: com 100 caixas, 48 lançamentos por segundo, com 0% de falha no POST, p95 de 24,5 ms e saldo fechando ao centavo. A meta de 50 por segundo do enunciado é do sistema de consolidação; esta medição é da ingestão. Medição a 65 lançamentos por segundo, com 100 caixas e 60 s: `tests/carga/resultado/caixas-ingestao-acima-50.json`. A taxa equivale a cerca de 48 vezes o pico estimado de um hipermercado (cerca de 1 por segundo).

A medição de 5 caixas da rodada anterior à correção do outbox não entra nesta tabela.

## Volume de referência (estimativa)

Os números desta seção são premissas, não medição. A categoria de loja, com mais de 30 checkouts, vem de uma referência de mercado (https://supervarejo.com.br/varejo/vizinhanca-supermercado-hipermercado-ou-atacarejo-o-que-define-cada-formato-do-varejo-alimentar), que não foi verificada nesta entrega.

Premissas de uma loja: 40 caixas, 18 horas de operação, uma venda a cada 2 a 3 minutos por caixa.

- Média: cerca de 0,3 lançamento por segundo, de 14 mil a 22 mil por dia, com valor de referência de cerca de 20 mil.
- Pico: cerca de 1 lançamento por segundo. Esse valor é premissa, não derivado das médias acima.

Projeção de rede: 300 lojas no pico somam cerca de 300 lançamentos por segundo centralizados. Isso fica fora do escopo desta entrega, pela [ADR 0007](docs/adr/0007-um-lojista-por-instancia.md) (um lojista por instância). A evolução natural é particionar por loja.

Cada lançamento é uma linha na tabela `lancamentos`. A tabela `saldo_diario` guarda só o agregado: uma linha por dia, com a data como chave.

## Autoscaling

### Medido: simulação local

Simulação local das regras de autoscaling da nuvem, para acompanhar a escala do Consolidado no ambiente de desenvolvimento. Não é o autoscaling de produção: em produção, esse papel é do KEDA (escala os consumidores pelo tamanho da fila do RabbitMQ), do HPA ou do ECS Service Auto Scaling.

O serviço `autoscaler` monta `/var/run/docker.sock`, o que dá controle total do Docker do host. Por isso ele só sobe com o perfil explícito:

```bash
docker compose --profile autoscaler up -d --build
```

Regras, em `infra/autoscaler/autoscaler.sh`:

- A cada 5 s, lê as requisições totais do nginx em `/nginx_status` e calcula req/s. Lê também as mensagens da fila `consolidado-lancamento-registrado` no RabbitMQ.
- Sobe para `ceil(req/s / 150)` réplicas. Se a fila passar de 100 mensagens, pede uma réplica a mais que a atual, independentemente do req/s. O resultado fica entre o mínimo e o máximo.
- Reduz uma réplica por vez, e só depois de 30 s seguidos de carga baixa.
- Se a métrica falhar, mantém as réplicas atuais e, ao voltar, mede um ciclo antes de decidir.

Variáveis: `AUTOSCALER_MIN` (padrão 2), `AUTOSCALER_MAX` (padrão 4) e `AUTOSCALER_RPS_POR_REPLICA` (padrão 150). O intervalo de 5 s e a janela de redução de 30 s estão no script, sem exposição no compose.

Para acompanhar:

1. Subir com mínimo 1: `AUTOSCALER_MIN=1 docker compose --profile autoscaler up -d --build`.
2. Painel em `http://localhost:8080`, no cartão Infraestrutura. Saldo e lista são buscados de novo quando passam de 5 s. Sem `--profile autoscaler`, o cartão mostra "autoscaler indisponível"; é o esperado.
3. Logs do autoscaler: `docker compose logs -f autoscaler`.
4. Carga por loja: `docker compose --profile carga run --rm --no-deps -e LOJAS=30,60,100,140,200 k6 run /scripts/lojas.js`.

Premissa da carga por loja: 1 lançamento por segundo e 4 leituras por segundo em cada loja. É estimativa, não medição de loja real.

Escada de 30 a 200 lojas, medida: `tests/carga/resultado/lojas-escada-200.json`, com `LOJAS=30,60,100,140,200`, um minuto por patamar e mínimo 1.

- 133.943 requisições, 0 falhas, p95 de 17,48 ms e média de 432 req/s.
- Limiares de falha passaram (0,00%): `http_req_failed{operacao:lancar}` com `rate<0.01` e `http_req_failed{operacao:ler}` com `rate<0.05`, na saída de console da mesma execução.
- Lançamentos: 26.799 POSTs, todos com check de status 201 e 0 falhas. A taxa-alvo do último patamar é 200/s, pelo desenho da escada; o resumo não traz a taxa efetiva por patamar.
- Leituras: todos os checks de status 200 passaram, então nenhuma leitura voltou com outro status, inclusive 429.
- Relato do autor, sem arquivo versionado com as transições: subida de 1 para 2 réplicas em 156 req/s, de 2 para 3 em 341 e de 3 para 4 em 471. Descida de 4 para 1, uma réplica a cada cerca de 37 s, depois de 30 s sem carga.
- Hipótese não verificada: o cache respondeu parte das leituras. O resumo não separa essa parte.

Ressalva: a escada não conferiu o fechamento do saldo. Isso foi provado na jornada de caixas, a 48 lançamentos por segundo.

Relato do autor, sem arquivo versionado: com mínimo 1 e lojas em 30, 40 e 60, foram 31.498 requisições com zero falhas. O autoscaler subiu de 1 para 2 réplicas a partir de 151 req/s e desceu de 2 para 1 após 30 s sem carga.

Acesso ao `/nginx_status`: o nginx aceita só redes privadas e nega as demais. Pelo host, a requisição passa pela NAT do Docker Desktop. Verificado neste ambiente, com HTTP 200 em `localhost:8082/nginx_status`. Isso é aceitável só em ambiente local.

### Plano, não medido: autoscaling de produção

O que a simulação local não cobre:

- Escrita: KEDA escala os consumidores pelo tamanho da fila do RabbitMQ. A fila segura o pico enquanto a nova réplica sobe. O tempo de religar uma instância ficou estimado em cerca de 14 s pela medição de queda (hipótese, ver seção RNF2).
- Leitura: HPA por CPU ou por requisições por segundo, com cache e resposta 429 segurando o excedente.
- Scale-down: janela de estabilização, para não derrubar réplicas em oscilação. A simulação local reduz uma réplica por vez após 30 s, sem janela de estabilização do HPA.
- ECS Service Auto Scaling: alternativa de produção na AWS, não testada aqui.

## Plano de escala do banco (plano, não medido)

O limite do banco não foi medido: gerador de carga e banco na mesma máquina mediriam a máquina, não o banco. O plano, em ordem:

- PgBouncer para o pool de conexões.
- Réplica de leitura do Postgres.
- Escala vertical.
- Upsert em lote no consumidor.
- Particionamento ou sharding por loja. Isso também elimina a linha quente do dia: a linha de `saldo_diario` que todas as escritas do dia atualizam.

## Segurança e escopo

- As APIs de lançamento e de saldo não têm autenticação de usuário nesta versão. Qualquer cliente que alcance a porta pode registrar lançamentos ou consultar saldos. As portas publicadas ficam só em `127.0.0.1`, o que limita o acesso a este computador.
- Desenho de produção, não implementado aqui: autenticação OIDC com JWT validado no gateway; idempotência por cliente, em vez do escopo global de `Idempotency-Key` (ADR 0009); segredos num gerenciador, como Secrets Manager ou Key Vault, no lugar de valores no compose.
- O cabeçalho `X-Api-Key` protege só as rotas administrativas, a reconciliação e o reprocessamento da DLQ. O valor padrão `chave-local-desafio` existe para o README rodar sem configuração. Em produção a chave é obrigatória, e o padrão não pode ser usado.
- O mapeamento de `/var/run/docker.sock` no compose serve só à simulação local do autoscaler. Em produção, o escalonamento não acessa o socket do Docker.
- Escolhas do desafio, declaradas: as actions do CI estão sem pin por SHA (`actions/checkout@v4`), a imagem `grafana/k6` não tem versão fixa e o exportador Prometheus é beta (`1.22.0-beta.1`).
- Em produção, a amostragem de traces guardaria 100% dos erros e das requisições lentas, e uma fração das requisições normais.
- Limite de taxa do `POST /lancamentos`: 100 registros por segundo por cliente, configurável em `LimiteDeLancamentos:PorSegundo`. Atrás do proxy, o `X-Forwarded-For` só é aceito quando vem do nginx, identificado pelo nome em `Proxies__Nomes` (`painel` no Lançamentos; `consolidado-gateway,painel` no Consolidado). O nome é resolvido por DNS a cada 10 s. Se a resolução de um nome falhar, a API registra um Warning e retira da lista só esse nome; os outros continuam confiáveis, e o limite conta o IP real de quem veio pelo proxy que falhou. O cancelamento no desligamento se propaga. O limitador conta também requisição inválida, por escolha: assim, uma rajada de lixo não escapa do limite. Os testes estão em `tests/Lancamentos.IntegrationTests/LimitePorIpAtrasDoProxyTests.cs`.
- A descrição recusa caracteres Unicode de formatação, categoria Cf, pelo mesmo motivo de controle: texto que inverte ou se esconde no registro (commit `6f0534a`).
- A impressão do corpo usada na chave de `Idempotency-Key` separa a origem com U+001F, que a descrição não pode conter, porque caracteres de controle são recusados (commit `62beb14`). Com `|`, uma descrição contendo `|painel` colidia com a mesma descrição sem esse trecho e com origem `painel`. Efeito a conhecer: só a impressão de lançamento com origem mudou; uma chave gravada antes dessa troca, com origem, não casa com o reenvio feito depois, e responde 422.
- Hipóteses de risco levantadas e descartadas, com a verificação de cada uma, estão em [docs/hipoteses-de-risco.md](docs/hipoteses-de-risco.md). A primeira confirmada, o forjamento de saldo pela fila com `guest:guest`, foi corrigida no `fe919ac`.
- Cabeçalhos de segurança no nginx, nos dois gateways: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer` e `server_tokens off`. O corpo de requisição é limitado a 16 KB no nginx, e o excesso responde 413. A Content-Security-Policy está em modo report-only (`Content-Security-Policy-Report-Only`), porque o Blazor não foi testado em navegador. Para ligar a política, basta trocar o nome do cabeçalho.
- `/metrics` é negado no gateway do Consolidado (porta 8082) e no proxy do painel, com 403. Pela porta direta da API de Lançamentos (8081, só em localhost), o limite de corpo de 16 KB vem do `MaxRequestBodySize` do Kestrel, definido nas duas APIs. Nesta versão não há amostragem configurada no código (nenhum `Sampler` nos serviços), e o padrão do SDK envia todos os traces ao Jaeger.

## Decisões

As decisões técnicas, com contexto, alternativas descartadas e consequências, estão em [docs/adr/](docs/adr/):

- [ADR 0001: .NET 10](docs/adr/0001-dotnet-10.md)
- [ADR 0002: Dois serviços com banco por serviço](docs/adr/0002-dois-servicos-banco-por-servico.md)
- [ADR 0003: RabbitMQ com MassTransit e Transactional Outbox](docs/adr/0003-rabbitmq-masstransit-outbox.md)
- [ADR 0004: Consolidado como projeção pré-calculada e cache](docs/adr/0004-consolidado-projecao-e-cache.md)
- [ADR 0005: PostgreSQL](docs/adr/0005-postgresql.md)
- [ADR 0006: Abordagem enxuta: ADR + TDD](docs/adr/0006-fluxo-enxuto-adr-tdd.md)
- [ADR 0007: Um lojista por instância como premissa](docs/adr/0007-um-lojista-por-instancia.md)
- [ADR 0008: Idempotência do consumidor por tabela de mensagens processadas](docs/adr/0008-idempotencia-do-consumidor.md)
- [ADR 0009: Trade-offs assumidos na entrega](docs/adr/0009-trade-offs-da-entrega.md)
- [ADR 0010: Correção de lançamentos e dias passados](docs/adr/0010-correcao-de-lancamentos-e-dias-passados.md)
- Data do lançamento: é a data local da loja, informada pelo cliente no corpo do `POST /lancamentos`. O serviço grava essa data como veio, sem recalculá-la pelo relógio do servidor, e o saldo do dia usa essa data. Consequência: um cliente com relógio errado ou fuso diferente lança no dia errado, e o serviço aceita essa data se ela estiver entre 365 dias atrás e 1 dia à frente, em UTC. Fora dessa janela, o registro responde 400 (`src/Lancamentos.Domain/Lancamento.cs`, commit `d0e712a`).
- Valor sem arredondamento: valores com mais de 2 casas são rejeitados com 400, e somas em decimal com 2 casas são exatas.
- Teto de valor: 1.000.000,00 por lançamento. Valor acima disso responde 400 (`src/Lancamentos.Domain/Lancamento.cs`).
- Estouro do saldo: se o total do dia no consolidado não cabe na coluna numérica (SQLSTATE 22003), a mensagem vai direto para a fila de erro, sem retentativa. O log de erro traz o id do lançamento e a data. Os outros lançamentos do dia continuam somando (`tests/Consolidado.IntegrationTests/EstouroDeSaldoTests.cs`).
- Descrição é texto livre, sem criptografia: não deve conter dado pessoal.
- Ajuste de configuração do RabbitMQ (commit `795d3ba`): relato do autor, sem artefato versionado, de que o uso de CPU em repouso caiu de picos de cerca de 420% para cerca de 1%.
- Outbox com ReadCommitted e QueryDelay de 100 ms (commit `22e1288`): sob escrita concorrente, o isolamento RepeatableRead padrão gerava erro 40001 e travava a entrega (234 de 1000 eventos em 60 s, na medição da correção). Com a mudança, 1000 de 1000 em 6 s. Prova: `tests/Lancamentos.IntegrationTests/OutboxSobConcorrenciaTests.cs`. Trade-off: consulta ao banco a cada 100 ms com o outbox ocioso.

## Melhorias futuras

- `X-Total-Count` e a página são lidos em duas consultas, sem snapshot comum: sob escrita concorrente, o total pode divergir em um da lista.

Estes itens não fazem parte da entrega atual.

- Desligar ou proteger o Swagger UI em produção real, e trocar a chave de API da rota `/admin` por autenticação de verdade, sem o valor padrão do compose.
- Reconstrução da projeção do Consolidado a partir do histórico de eventos.
- Cache distribuído para eliminar a divergência de até 5 s entre réplicas.
- Teste de componente do painel (bUnit).
- Executar a carga no CI.
- Autenticação e autorização nos endpoints.
- Mais de um lojista, com `LojistaId` no domínio, na projeção e nas chaves (ver ADR 0007).
- Rotina automática para reprocessar mensagens da DLQ, sem chamada manual.
- Política de retenção ou arquivamento da tabela de mensagens processadas (ver ADR 0008).
- Versionamento da API.
- Expiração das chaves de `Idempotency-Key`: hoje não expiram, e a tabela `chaves_idempotencia` cresce com cada chave usada.
- Estorno pelo painel: a rota existe só na API; o painel mostra o estorno na lista, mas não tem botão para estornar.
- Saldo acumulado entre dias: hoje o saldo é por dia. Um saldo acumulado exige a soma dos saldos anteriores ou uma projeção contínua.
- Paginação por cursor: hoje a listagem usa `Skip` e `Take` (`src/Lancamentos.Infrastructure/Adaptadores.cs`, em `ListarPorDataAsync`). Com cursor, por exemplo keyset no `id` UUID v7, a página seguinte não depende do deslocamento.
- Versão do contrato do evento: o evento `LancamentoRegistrado` (`src/FluxoCaixa.Contracts/LancamentoRegistrado.cs`) não tem campo de versão. Evolução aditiva, com campos novos opcionais, mantém compatibilidade com consumidores antigos.
