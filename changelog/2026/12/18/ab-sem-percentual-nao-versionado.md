# 2026-12-18 · teste de disponibilidade sem percentuais não versionados

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`: frase do teste A/B sem os percentuais de 9,77% e 7,36%, porque o resumo dessas execuções não está versionado. Réplicas atrás de nginx descritas como sem resultado versionado no momento.
- `docs/adr/0004-consolidado-projecao-e-cache.md`: mesma correção na medição de disponibilidade.
- `docs/checklist.md`: linha de RNF2 com a mesma correção.

## Verificado nesta rodada

- Busca por `9,77`, `7,36`, `4 segundos` e `em teste` em `README.md` e `docs/`: sem ocorrências restantes.

## Pendente

- Resultado do teste de disponibilidade com arquivo versionado, por exemplo `tests/carga/resultado/resumo-reinicio-1-instancia.json`. Sem ele, nenhum percentual entra no README.
- Decisão sobre réplicas atrás de nginx até o congelamento: entregues, com o teste versionado, ou limitação conhecida, com réplicas nas melhorias futuras.

## Não alterado

- Código em `src/` e `tests/`.
- `docker-compose.yml` e `infra/`, em alteração do Coder.
- Resultados de carga, que pertencem ao coordenador.
