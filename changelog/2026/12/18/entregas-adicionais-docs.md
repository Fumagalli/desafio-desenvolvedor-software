# 2026-12-18 · documentação das entregas adicionais

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`: seção Entregas adicionais com painel, observabilidade, reprocessamento da fila de erro e réplicas. Seção Painel, observabilidade e administração com o status de cada item. Portas do painel e do Jaeger na tabela. Melhoria futura de proteger `/admin` e o Swagger UI com autenticação.
- `docs/checklist.md`: seção Entregas adicionais, separada dos requisitos do enunciado.

## Verificado nesta rodada

- Commits `4b488a0`, `8f731db`, `173cec6` e `80aaed3` no histórico.
- `src/Consolidado.Api/Program.cs`: rota `POST /admin/dlq/reprocessar` sem autenticação.
- `src/Consolidado.Infrastructure/ReprocessadorFilaDeErro.cs`: movimentação da fila de erro para a fila principal.
- `tests/Consolidado.IntegrationTests/ReprocessamentoFilaDeErroTests.cs`: prova a movimentação de mensagens, não a consolidação.
- `infra/nginx/consolidado.conf`: balanceamento do Consolidado com resolução de DNS do Docker.

## Pendente

- Trace completo do fluxo POST, outbox, RabbitMQ e consumidor no Jaeger.
- Validação ponta a ponta do painel com o compose.
- Números de queda das duas réplicas, com resumo versionado.
- Commit do `docker-compose.yml` e da pasta `infra/`, que hoje estão na árvore de trabalho e são citados pelo README e pelo checklist.

## Não alterado

- Código em `src/` e `tests/`.
- `docker-compose.yml` e `infra/`, que estão na árvore de trabalho e entram em commit separado.
- Resultados de carga, que entram em commit separado.
