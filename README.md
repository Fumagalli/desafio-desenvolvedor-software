# Fluxo de caixa: lançamentos e saldo consolidado diário

> Status: versão para revisão. A API de Lançamentos sobe pelo Docker Compose. O serviço de Consolidado está commitado (`66a55c3`, `f67fdb0`), com verificação ponta a ponta pendente.

## Visão geral

Um lojista registra créditos e débitos do dia a dia e consulta o saldo consolidado de cada dia.

O sistema é formado pelos serviços de **Lançamentos** e **Consolidado**. Cada um tem processo e banco de dados próprios. O registro de um lançamento não depende da disponibilidade do Consolidado: o lançamento é gravado e o evento correspondente fica registrado no outbox até ser publicado no RabbitMQ. O Consolidado consome esses eventos e mantém uma projeção do saldo por dia.

Decisões técnicas e seus motivos estão em [docs/adr/](docs/adr/). Os requisitos do enunciado e o estado de cada um estão em [docs/checklist.md](docs/checklist.md).

## Estado da entrega

**Verificado**

- Domínio de lançamento com testes unitários. `dotnet test FluxoCaixa.slnx` aprovou todos os testes na árvore de trabalho de 18/12, incluindo os testes do Consolidado, que ainda não estão commitados.
- API de Lançamentos no Docker Compose. `GET http://localhost:8081/health` respondeu 200 no ambiente local de 18/12.
- Configuração do Docker Compose válida: `docker compose config` sem erros.

**Implementado, verificação ponta a ponta pendente**

- Endpoints de Lançamentos (`POST /lancamentos`, `GET /lancamentos/{id}`, `GET /lancamentos?data=`). Código commitado (`6cf1db1`). Os exemplos deste README foram conferidos contra o código, mas não executados contra o ambiente em uso.
- Persistência em PostgreSQL com outbox (`6cf1db1`). A publicação no RabbitMQ e o consumo pelo Consolidado não foram verificados ponta a ponta.
- Serviço de Consolidado (`src/Consolidado.*`, `tests/Consolidado.Tests`): `GET /saldos/{data}` e consumo de eventos. Código commitado (`66a55c3`, `f67fdb0`), sem verificação ponta a ponta.
- Script de carga k6 (`tests/carga/saldo-50rps.js`, commit `b5a88f4`). Não executado.

**Planejado**

- Execução do teste de carga com resultado medido, registrado em `tests/carga/resultado/`.
- Verificação ponta a ponta da stack completa, incluindo o fluxo lançamento, outbox, RabbitMQ e saldo consolidado.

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

Subir toda a stack, com as imagens reconstruídas:

```bash
docker compose up --build
```

Portas expostas no host, conforme `docker-compose.yml`:

| Serviço | Endereço | Observação |
| --- | --- | --- |
| API de Lançamentos | `http://localhost:8081` | |
| API do Consolidado | `http://localhost:8082` | |
| RabbitMQ (AMQP) | `localhost:5672` | |
| Painel do RabbitMQ | `http://localhost:15672` | usuário e senha `guest` |
| PostgreSQL de Lançamentos | `localhost:5432` | usuário `postgres`, senha `postgres` |
| PostgreSQL do Consolidado | `localhost:5433` | usuário `postgres`, senha `postgres` |

As credenciais são de desenvolvimento local e estão no `docker-compose.yml`.

Rodar a suíte de testes, na raiz do repositório:

```bash
dotnet test FluxoCaixa.slnx
```

Rodar o teste de carga, com a API do Consolidado no ar. Os resultados vão para `tests/carga/resultado/`:

```bash
docker compose --profile carga run --rm k6
```

Pendência: a pasta `tests/carga/resultado/` precisa estar versionada, com `.gitkeep`, para o comando funcionar em um clone limpo. Sem ela, o comando falha ao gravar `resumo.json`. Pendência registrada para o coordenador.

## Endpoints

### Lançamentos

Contrato: `POST /lancamentos` recebe `tipo` (`Credito` ou `Debito`), `valor` (decimal positivo, com no máximo 2 casas), `data` (`AAAA-MM-DD`) e `descricao` (opcional, até 200 caracteres).

Registrar um crédito:

```bash
curl -i -X POST http://localhost:8081/lancamentos \
  -H "Content-Type: application/json" \
  -d '{"tipo":"Credito","valor":150.75,"data":"2026-12-18","descricao":"Venda balcão"}'
```

Resposta esperada: `201 Created`, com o cabeçalho `Location: /lancamentos/{id}` e o corpo `{"id", "tipo", "valor", "data", "descricao", "criadoEm"}`.

Consultar um lançamento pelo identificador:

```bash
curl -i http://localhost:8081/lancamentos/{id}
```

Listar os lançamentos de uma data, paginados (`tamanho` vai de 1 a 200):

```bash
curl "http://localhost:8081/lancamentos?data=2026-12-18&pagina=1&tamanho=50"
```

Verificar se o serviço está ativo:

```bash
curl -i http://localhost:8081/health
```

Os exemplos foram conferidos contra o código do endpoint. Não foram executados contra o ambiente em uso, para não gravar lançamentos nele.

### Consolidado

`GET /saldos/{data}` devolve o saldo consolidado do dia. Dia sem movimento devolve saldo zero.

```bash
curl -i http://localhost:8082/saldos/2026-12-18
```

Formato da resposta, conforme o código do domínio: `{"data", "totalCreditos", "totalDebitos", "saldo"}`. O endpoint está commitado (`66a55c3`, `f67fdb0`), mas ainda não foi executado contra o ambiente.

## Requisitos não funcionais

**Operação mesmo com falha do consolidado (RNF1).** O registro de lançamentos grava no próprio banco e publica o evento pelo outbox. Não há chamada síncrona ao Consolidado no caminho de escrita. Detalhes na [ADR 0002](docs/adr/0002-dois-servicos-banco-por-servico.md) e na [ADR 0003](docs/adr/0003-rabbitmq-masstransit-outbox.md). Status: não verificado ponta a ponta.

**Volume de 50 por segundo com perda máxima de 5% (RNF2).** Os 5% de tolerância valem só para requisições HTTP de leitura do saldo a 50 req/s. Eventos de ingestão têm perda zero, com fila, retry e fila de mensagens mortas (DLQ). O saldo é lido de uma projeção pré-calculada, com OutputCache de 5 segundos e limitador de 200 req/s com fila. O 429 do limitador é contabilizado como perda acima da capacidade. A ingestão é idempotente por `INSERT ... ON CONFLICT (lancamento_id) DO NOTHING` (ADR 0008). Detalhes na [ADR 0004](docs/adr/0004-consolidado-projecao-e-cache.md).

O script `tests/carga/saldo-50rps.js` aplica o limiar `http_req_failed < 0.05` e `p(95) < 500 ms` a 50 req/s durante 60 segundos.

Roteiro para verificar a operação com o Consolidado fora do ar (RNF1). Ainda não executado.

Primeiro suba a stack completa e deixe o Consolidado subir ao menos uma vez, para que a fila de consumo exista. Se o Consolidado nunca tiver subido, eventos publicados nesse intervalo podem se perder.

```bash
docker compose up -d --build
docker compose stop consolidado-api
curl -i -X POST http://localhost:8081/lancamentos -H "Content-Type: application/json" \
  -d '{"tipo":"Debito","valor":10.00,"data":"2026-12-18","descricao":"Teste RNF1"}'
docker compose start consolidado-api
curl -i http://localhost:8082/saldos/2026-12-18
```

Resultado esperado: o POST responde `201 Created` com o Consolidado parado, e o saldo converge após o Consolidado voltar. Esse resultado precisa ser registrado antes de ser tratado como comprovado.

Resultado medido: **não medido**. Nenhum número de carga é apresentado aqui até a execução. Quando o k6 rodar, este bloco recebe os valores de req/s, `http_req_failed`, p95 e o caminho do resumo, `tests/carga/resultado/resumo.json`.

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

## Melhorias futuras

Estas itens não fazem parte da entrega atual.

- Reconstrução da projeção do Consolidado a partir do histórico de eventos.
- Cache distribuído, caso o Consolidado rode em mais de uma instância.
- Teste de carga automatizado para RNF1 e RNF2, com resultados versionados.
- Autenticação e autorização nos endpoints.
- Mais de um lojista, com `LojistaId` no domínio, na projeção e nas chaves (ver ADR 0007).
- Painel e rotina para reprocessar mensagens da DLQ.
- Política de retenção ou arquivamento da tabela de mensagens processadas (ver ADR 0008).
- Versionamento da API e contrato OpenAPI publicado.
