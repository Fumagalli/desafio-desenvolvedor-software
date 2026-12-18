# Fluxo de caixa: lançamentos e saldo consolidado diário

> Status: em construção. Este README é um rascunho. Os comandos de execução ficam como TODO até a equipe confirmar a implementação.

## Visão geral

Um lojista registra créditos e débitos do dia a dia e consulta o saldo consolidado de cada dia.

O sistema é formado pelos serviços de **Lançamentos** e **Consolidado**. Cada um tem processo e banco de dados próprios. O registro de um lançamento não depende da disponibilidade do Consolidado: o lançamento é gravado e o evento correspondente fica registrado no outbox até ser publicado no RabbitMQ. O Consolidado consome esses eventos e mantém uma projeção do saldo por dia.

Decisões técnicas e seus motivos estão em [docs/adr/](docs/adr/). Os requisitos do enunciado e o estado de cada um estão em [docs/checklist.md](docs/checklist.md).

## Estado da entrega

Esta seção separa o que está entregue e verificado do que está em andamento e do que é melhoria futura.

**Entregue e verificado**

- Domínio de lançamento: registro de crédito ou débito com validações no método fábrica `Registrar`, exceção de domínio (`DomainException`) e testes unitários (commit `8f18dc7`).
- Decisões técnicas documentadas nas ADRs 0001 a 0008.
- Checklist de requisitos com citação literal do enunciado.

**Implementado no código, verificação ponta a ponta pendente**

- API de Lançamentos: `POST /lancamentos`, `GET /lancamentos/{id}`, `GET /lancamentos?data=`, `GET /health`.
- Persistência em PostgreSQL com outbox e publicação no RabbitMQ.

**Planejado, ainda não entregue**

- Serviço de Consolidado: consumo de eventos, projeção do saldo diário, consulta com OutputCache e limitador de taxa.
- Teste de carga com k6 para os requisitos não funcionais.
- Docker Compose com todos os serviços.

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
        Container(consolidado, "Consolidado", "ASP.NET Core (.NET 10), planejado", "Consome eventos e serve o saldo diário")
        ContainerDb(db_cons, "Banco do Consolidado", "PostgreSQL", "Projeção do saldo por dia")
    }

    Rel(lojista, api_lanc, "Registra e consulta lançamentos", "HTTPS/JSON")
    Rel(api_lanc, db_lanc, "Grava lançamento e outbox na mesma transação")
    Rel(worker, db_lanc, "Lê outbox pendente")
    Rel(worker, broker, "Publica evento de lançamento")
    Rel(broker, consolidado, "Entrega evento de lançamento")
    Rel(consolidado, db_cons, "Atualiza saldo do dia")
    Rel(lojista, consolidado, "Consulta saldo diário", "HTTPS/JSON")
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

- .NET SDK 10 (ver [ADR 0001](docs/adr/0001-dotnet-10.md))
- Docker e Docker Compose, para subir PostgreSQL e RabbitMQ
- TODO: versões exatas e ferramentas adicionais, confirmadas pela equipe

## Como rodar

```bash
docker compose up --build
```

As portas de cada serviço serão confirmadas após a publicação do `docker-compose.yml`. TODO: incluir a URL base da API e a porta do RabbitMQ.

Execução da suíte de testes: TODO, confirmar o comando (`dotnet test` na raiz da solução) após a verificação do Coder.

## Endpoints

Lançamentos (implementado no código; verificação ponta a ponta pendente):

| Método | Rota | Descrição |
| --- | --- | --- |
| `POST` | `/lancamentos` | Registra um crédito ou débito |
| `GET` | `/lancamentos/{id}` | Consulta um lançamento pelo identificador |
| `GET` | `/lancamentos?data=AAAA-MM-DD&pagina=1&tamanho=50` | Lista os lançamentos de uma data, paginados |
| `GET` | `/health` | Verifica se o serviço está ativo |

Consolidado (planejado): consulta do saldo diário. Contrato a definir com a implementação.

TODO: incluir exemplos de requisição e resposta confirmados pela equipe.

## Requisitos não funcionais

**Operação mesmo com falha do consolidado (RNF1).** O registro de lançamentos grava no próprio banco e publica o evento pelo outbox. Não há chamada síncrona ao Consolidado no caminho de escrita. Detalhes na [ADR 0002](docs/adr/0002-dois-servicos-banco-por-servico.md) e na [ADR 0003](docs/adr/0003-rabbitmq-masstransit-outbox.md).

**Volume de 50 por segundo com perda máxima de 5% (RNF2).** Os 5% de tolerância valem só para requisições HTTP de leitura do saldo a 50 req/s, medidas com k6 (limiar `http_req_failed < 0.05`). Eventos de ingestão têm perda zero, com fila, retry e fila de mensagens mortas (DLQ). O saldo é lido de uma projeção pré-calculada, com OutputCache de 5 segundos e limitador de 200 req/s com fila. O 429 do limitador é contabilizado como perda acima da capacidade. A ingestão é idempotente por `INSERT ... ON CONFLICT (lancamento_id) DO NOTHING` (ADR 0008). Detalhes na [ADR 0004](docs/adr/0004-consolidado-projecao-e-cache.md).

Status: as duas metas dependem de teste de carga, que ainda não foi executado. Nenhum resultado medido é apresentado aqui até haver execução registrada.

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

- Reconstrução da projeção do Consolidado a partir do histórico de eventos.
- Cache distribuído, caso o Consolidado rode em mais de uma instância.
- Teste de carga automatizado para RNF1 e RNF2, com resultados versionados.
- Autenticação e autorização nos endpoints.
- Mais de um lojista, com `LojistaId` no domínio, na projeção e nas chaves (ver ADR 0007).
- Painel e rotina para reprocessar mensagens da DLQ.
- Política de retenção ou arquivamento da tabela de mensagens processadas (ver ADR 0008).
- Versionamento da API e contrato OpenAPI publicado.
