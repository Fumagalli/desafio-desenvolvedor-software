# ADR 0005: Usar PostgreSQL

Status: Aceita, revisável com dado novo.

## Contexto

Cada serviço (ADR 0002) precisa de um banco transacional. Os lançamentos exigem consistência transacional. O outbox da ADR 0003 precisa gravar o evento na mesma transação do lançamento. O projeto precisa rodar localmente com Docker.

## Decisão

Usar PostgreSQL como banco dos dois serviços, uma instância por serviço, com acesso por Entity Framework Core e o provedor Npgsql.

## Alternativas descartadas

- SQL Server: adequado ao ecossistema Microsoft, mas a imagem de container exige aceitar licença e consome mais memória para uma execução local simples.
- MongoDB: não oferece vantagem clara para lançamentos com transação e saldo agregado. Complica o outbox transacional.
- SQLite: não atende dois processos concorrentes com bancos separados em container.

## Ganho

- Transações ACID para gravar lançamento e outbox juntos.
- Imagem oficial leve, sem custo de licença, fácil de subir no Docker Compose.
- Suporte do MassTransit ao outbox com Entity Framework Core sobre PostgreSQL.

## Consequências

- Migrações do Entity Framework precisam ser versionadas e aplicadas antes de iniciar cada serviço. Isso entra no README.
- Os dois bancos são instâncias separadas no Compose, em linha com a ADR 0002.
