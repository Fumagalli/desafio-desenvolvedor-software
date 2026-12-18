# 2026-12-18 · trace versionado e ajustes de melhorias futuras

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`:
  - observabilidade cita o trace versionado em `tests/observabilidade/trace-post-lancamento.json`, com traceID, 9 spans e commit `e81bf61`;
  - melhorias futuras: carga no CI, versionamento da API, cache distribuído para a divergência de até 5 s entre réplicas, Swagger e `/admin` numa linha só.
- `docs/checklist.md`: observabilidade como atendido, com o arquivo do trace como evidência.

## Verificado nesta rodada

- Commit `e81bf61` no histórico, com `tests/observabilidade/trace-post-lancamento.json`.
- O arquivo tem o traceID `3aeebb3399a14ea0254b4a732950d077`, 9 spans: 5 de `lancamentos-api` e 4 de `consolidado-api`.
- Consulta ao Jaeger local nesta rodada: nenhum trace de múltiplos serviços nas últimas 3 horas. Por isso a evidência é o arquivo versionado, não a consulta ao vivo.

## Corrige

- A entrada anterior desta data dizia "relatado, fora do repositório" e "arquivo não versionado". Ambos estão superados pelo arquivo versionado.

## Não alterado

- Código em `src/` e `tests/`.
- Capacidade, que tem commit próprio.
