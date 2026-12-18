# 2026-12-18 · outbox com ReadCommitted registrado na ADR 0003 e nas Decisões

Branch: `feat/fluxo-de-caixa`

## Alterado

- `docs/adr/0003-rabbitmq-masstransit-outbox.md`, seção Consequências: o problema do isolamento RepeatableRead sob escrita concorrente, a correção com ReadCommitted e QueryDelay de 100 ms, a prova e o trade-off.
- `README.md`, seção Decisões: linha com o mesmo fato, apontando para a prova.

## Verificado nesta rodada

- Commit `22e1288` no histórico: `src/Lancamentos.Infrastructure/DependencyInjection.cs` define `IsolationLevel.ReadCommitted` e `QueryDelay` de 100 ms no outbox.
- `tests/Lancamentos.IntegrationTests/OutboxSobConcorrenciaTests.cs` existe: 1000 eventos, limite de 60 s, e asserção de que todos estão na fila.

## Não verificado

- Os números antes e depois (234 de 1000 em 60 s, e 1000 de 1000 em 6 s) são da medição da correção. Não há log versionado deles. A prova versionada é o teste; os números ficam marcados como medição de correção.
