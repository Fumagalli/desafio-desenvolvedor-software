# 2026-12-18 · RNF2 com números da stack estável, Swagger e ajuste do RabbitMQ

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`:
  - resultados de RNF2 com os dois cenários medidos (uma data com cache e datas variadas), com resumos versionados e o A/B de disponibilidade;
  - seção Documentação da API, com Swagger UI nas duas APIs e nota de exposição em Production;
  - linha de decisão para o ajuste de CPU do RabbitMQ;
  - melhoria futura de desligar ou proteger o Swagger em produção real.
- `docs/adr/0004-consolidado-projecao-e-cache.md`: medições de RNF2 atualizadas e teste A/B com uma instância, com a próxima etapa de duas réplicas.
- `docs/checklist.md`: linha de RNF2 com os números novos e linha de documentação com o Swagger.

## Verificado nesta rodada

- Commits `9e9c8ec`, `08bfabf` e `795d3ba` no histórico.
- `tests/carga/resultado/resumo.json`: 3001 requisições, 0,00% de falha, p95 de 1,17 ms.
- `tests/carga/resultado/resumo-datas-variadas.json`: 3001 requisições, 0,00% de falha, p95 de 3,61 ms.
- `src/Lancamentos.Api/Program.cs` e `src/Consolidado.Api/Program.cs`: `MapOpenApi` e `UseSwaggerUI` sem checagem de ambiente.

## Não alterado

- Código em `src/` e `tests/`.
- `docker-compose.yml` e `infra/`, que estão em alteração do Coder e não entram nesta rodada.
- Resultados de carga, que pertencem ao coordenador.
