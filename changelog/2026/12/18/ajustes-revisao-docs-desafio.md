# 2026-12-18 · ajustes de revisão nos docs do desafio

Branch: `feat/fluxo-de-caixa`

## Alterado

- `docs/adr/0004-consolidado-projecao-e-cache.md`: interpretação do RNF2 declarada e coberta (leitura e ingestão), idempotência com tabela de mensagens processadas na mesma transação do upsert, remoção de "por lojista".
- `docs/adr/0001-dotnet-10.md`: .NET 8 descrito como já fora de suporte.
- `docs/adr/0006-fluxo-enxuto-adr-tdd.md`: removidas referências a regras internas, por se tratar de repositório público.
- `docs/checklist.md`: linhas de Papel (value objects, tratamento de erro) e de RNF2 corrigidas para o que o código e a ADR 0004 fazem.

## Não alterado

- Código em `src/` e `tests/`.
