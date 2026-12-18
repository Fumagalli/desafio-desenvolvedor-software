# 2026-12-18 · README e ADRs 0004 a 0008

Branch: `feat/fluxo-de-caixa`

## Adicionado

- `README.md`: visão geral, estado da entrega (entregue, implementado sem verificação, planejado), arquitetura com diagrama C4 de contêiner e fluxo de lançamento, pré-requisitos, como rodar, endpoints, requisitos não funcionais, decisões e melhorias futuras.
- `docs/adr/0007-um-lojista-por-instancia.md`: premissa de um lojista por instância.
- `docs/adr/0008-idempotencia-do-consumidor.md`: idempotência do consumidor por tabela de mensagens processadas.

## Alterado

- `docs/adr/0004-consolidado-projecao-e-cache.md`: RNF2 reescrito. Perda zero na ingestão, 5% só em leitura HTTP medida com k6, OutputCache de 5 s, limitador de 200 req/s com fila e 429 contado como perda acima da capacidade.
- `docs/adr/0006-fluxo-enxuto-adr-tdd.md`: título "Abordagem enxuta: ADR + TDD" e remoção de referências a processo interno.
- `docs/checklist.md`: tratamento de erro e RNF2 alinhados às ADRs; validações no método fábrica `Registrar`.

## Não alterado

- Código em `src/` e `tests/`, que pertence à sessão de implementação.
