# 2026-12-18 · README com verificação do compose e dos testes

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`: TODOs substituídos por portas do `docker-compose.yml`, comandos de execução, pré-requisito de SDK fixado em `global.json` e exemplos de `curl` conferidos contra o código. Estado da entrega separado em verificado, implementado sem verificação ponta a ponta e planejado. Roteiro de RNF1 incluído como procedimento ainda não executado.

## Verificado nesta rodada

- `dotnet test FluxoCaixa.slnx`: todos os testes aprovados na árvore de trabalho.
- `docker compose config`: sem erros.
- `GET http://localhost:8081/health`: 200 no ambiente local.

## Não alterado

- Código em `src/` e `tests/`, que pertence à sessão de implementação.
