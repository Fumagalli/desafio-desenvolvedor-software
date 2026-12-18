# 2026-12-18 · README e checklist com evidências de execução

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`: estado da entrega com execução ponta a ponta, RNF1 e RNF2 medidos em 18/12. Portas de Postgres removidas, por não serem publicadas no host. Exemplos de `curl` atualizados para os payloads executados. Limitação de eventos antes da primeira subida do Consolidado descrita. Cenário de k6 descrito como leitura de uma data com OutputCache.
- `docs/checklist.md`: linhas atualizadas com evidências reais. Ingestão a 50 eventos por segundo e leitura com datas variadas continuam em andamento.
- `docs/adr/0004-consolidado-projecao-e-cache.md`: limitação da fila antes da primeira subida, medição de RNF2 e itens não medidos.
- `docs/adr/0001-dotnet-10.md`: frase de decisão sem atribuição interna.

## Verificado nesta rodada

- `grep` sobre `README.md` e `docs/`: sem menção a sessões de bastidor, pessoas ou arquivos de processo interno.
- `tests/carga/resultado/resumo.json`: 3001 requisições, 5 falhas, p95 de 1,28 ms, lidos diretamente.

## Não alterado

- Código em `src/` e `tests/`.
- Compose e pasta de resultado do k6.
