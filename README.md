# Fluxo de caixa: lançamentos e saldo consolidado diário

> Status: entrega ponta a ponta executada em 18/12. Ver a seção [Estado da entrega](#estado-da-entrega) para o que foi verificado e com qual evidência.

## Visão geral

Um lojista registra créditos e débitos do dia a dia e consulta o saldo consolidado de cada dia.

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

**Não medido ainda**

- Ingestão a 50 eventos por segundo. O requisito de perda zero nessa parte não tem medição.
- Disponibilidade com reinício de instância. Com uma instância, um reinício pode estourar o limite de 5% (ver seção RNF2). Réplicas atrás de nginx: sem resultado versionado no momento.

**Entregas adicionais**

- Painel de saldo: em validação. Detalhes em [Painel de saldo](#painel-de-saldo).
- Observabilidade com OpenTelemetry: instrumentação presente; trace ponta a ponta não verificado nesta entrega. Detalhes em [Observabilidade com OpenTelemetry](#observabilidade-com-opentelemetry).
- Reprocessamento da fila de erro: implementado e testado na movimentação entre filas. Detalhes em [Reprocessamento da fila de erro](#reprocessamento-da-fila-de-erro).
- Duas réplicas do Consolidado atrás de nginx: em validação. Sem commit até o congelamento, passa para melhorias futuras, com a limitação de instância única.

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

## Pré-requisitos

- .NET SDK 10.0.405, fixado em `global.json` (ver [ADR 0001](docs/adr/0001-dotnet-10.md)), para rodar os testes fora do contêiner.
- Docker com Docker Compose. Verificado com Docker 29 e Docker Compose v5.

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
| Painel do RabbitMQ | `http://localhost:15672` | usuário e senha `guest` |

As credenciais são de desenvolvimento local e estão no `docker-compose.yml`.

Rodar a suíte de testes, na raiz do repositório:

```bash
dotnet test FluxoCaixa.slnx
```

Requer Docker em execução: os testes de integração sobem PostgreSQL e RabbitMQ via Testcontainers.

Rodar o teste de carga, com a API do Consolidado no ar. O resultado vai para `tests/carga/resultado/resumo.json`:

```bash
docker compose --profile carga run --rm k6
```

## Endpoints

### Lançamentos

Contrato: `POST /lancamentos` recebe `tipo` (`Credito` ou `Debito`), `valor` (decimal positivo, com no máximo 2 casas), `data` (`AAAA-MM-DD`) e `descricao` (opcional, até 200 caracteres).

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

Resposta esperada em ambos: `201 Created`, com o cabeçalho `Location: /lancamentos/{id}` e o corpo `{"id", "tipo", "valor", "data", "descricao", "criadoEm"}`.

Valor inválido, por exemplo negativo, responde `400` com ProblemDetails:

```bash
curl -i -X POST http://localhost:8081/lancamentos \
  -H "Content-Type: application/json" \
  -d '{"tipo":"Credito","valor":-10,"data":"2026-12-17"}'
```

Consultar um lançamento pelo identificador:

```bash
curl -i http://localhost:8081/lancamentos/{id}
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

## Documentação da API

As duas APIs expõem OpenAPI nativo do .NET 10 com Swagger UI:

- Lançamentos: `http://localhost:8081/swagger`
- Consolidado: `http://localhost:8082/swagger`

A especificação fica em `/openapi/v1.json` de cada serviço.

O Swagger UI está exposto também em Production, de propósito, para facilitar a avaliação desta entrega. Em produção real ele deve ser desligado ou protegido.

## Painel, observabilidade e administração

### Painel de saldo

Painel em Blazor WebAssembly, servido em `http://localhost:8080`. A tela inicial mostra, para o dia escolhido, o saldo do dia (crédito, débito e saldo), a lista de lançamentos e um formulário para registrar um novo lançamento. O painel chama as APIs pelo próprio contêiner, em `/api/lancamentos/` e `/api/consolidado/`.

Se o saldo estiver indisponível, o painel informa que o registro de lançamentos não depende dele.

Status: em validação ponta a ponta com o compose. O serviço `painel` e o `infra/painel.Dockerfile` estão em alteração e ainda não estão commitados; até o commit, a porta `8080` não existe no repositório.

### Observabilidade com OpenTelemetry

As duas APIs exportam traces por OTLP para o Jaeger, em `http://localhost:16686`.

O trace esperado do registro de um lançamento vai do `POST /lancamentos` até a gravação no outbox, a publicação no RabbitMQ e o consumo pelo Consolidado.

Status: instrumentação presente; trace ponta a ponta não verificado nesta entrega. A porta `16686` do Jaeger está no `docker-compose.yml` em alteração, ainda não commitado; até o commit, o endereço não existe no repositório. O trace fica como melhoria futura se não for verificado até o congelamento.

### Reprocessamento da fila de erro

`POST /admin/dlq/reprocessar`, no Consolidado, devolve para a fila do consumidor as mensagens que estavam na fila de erro. A resposta é `{"movidas": N}`, com o número de mensagens movidas.

```bash
curl -i -X POST http://localhost:8082/admin/dlq/reprocessar
```

O teste de integração `ReprocessamentoFilaDeErroTests` prova apenas a movimentação: as mensagens saem da fila de erro e voltam para a fila principal. Não prova que, depois disso, o saldo seja consolidado com sucesso.

A rota não tem autenticação e está exposta em Production, de propósito, para a avaliação. Em uso real ela deve ser protegida ou desligada.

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

Teste de disponibilidade (A/B). Uma execução de leitura coincidiu com a recriação do contêiner e teve falhas sem resposta. Reproduzido de propósito, reiniciando a instância durante o teste, também houve falhas sem resposta, sem nenhum 429 nem 5xx. O resultado desse teste ainda não está versionado no repositório, por isso nenhum percentual é citado aqui. Com uma instância, um reinício pode estourar o limite de 5%.

A ingestão a 50 eventos por segundo não foi medida.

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
- Ajuste de configuração do RabbitMQ (commit `795d3ba`): o uso de CPU em repouso caiu de picos de cerca de 420% para cerca de 1%, segundo medição feita em 18/12.

## Melhorias futuras

Estes itens não fazem parte da entrega atual.

- Medir a ingestão a 50 eventos por segundo.
- Desligar ou proteger o Swagger UI em produção real.
- Proteger `/admin` e o Swagger UI com autenticação antes de qualquer uso real.
- Verificar ponta a ponta o trace do registro de lançamento até o consumidor no Jaeger, caso não seja verificado até a entrega.
- Duas réplicas do Consolidado atrás de nginx com medição versionada de queda, caso o commit não saia até a entrega. Sem elas, o Consolidado roda com instância única.
- Reconstrução da projeção do Consolidado a partir do histórico de eventos.
- Cache distribuído, caso o Consolidado rode em mais de uma instância.
- Teste de carga automatizado para RNF1 e RNF2, com resultados versionados.
- Autenticação e autorização nos endpoints.
- Mais de um lojista, com `LojistaId` no domínio, na projeção e nas chaves (ver ADR 0007).
- Painel e rotina para reprocessar mensagens da DLQ.
- Política de retenção ou arquivamento da tabela de mensagens processadas (ver ADR 0008).
- Versionamento da API e contrato OpenAPI publicado.
