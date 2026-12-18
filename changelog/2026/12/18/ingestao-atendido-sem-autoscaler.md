# 2026-12-18 · ingestão sob carga mantida como atendido; seção de autoscaling retirada

Branch: `feat/fluxo-de-caixa`

## Alterado

- `docs/checklist.md`: linha de ingestão sob carga com 100 caixas, 48 lançamentos por segundo, 0% de falha no POST, p95 de 24,5 ms e saldo fechando ao centavo. Status mantido como atendido. A meta de 50 por segundo é do sistema de consolidação, conforme o enunciado.
- `README.md`:
  - Ingestão na seção de jornada, com a mesma formulação e a explicação de que a medição é da ingestão;
  - seção "Evolução: autoscaling (plano, não medido)" retirada, a pedido do coordenador, que pediu que nada sobre o autoscaler entrasse antes da publicação das 12h40.

## Verificado nesta rodada

- `tests/carga/caixas.js` e `tests/carga/caixas.sh` não registram a profundidade da fila: a afirmação de fila sem acumulação é relato do coordenador, sem registro versionado.
- Busca por autoscaling, KEDA, HPA e scale-down em `README.md`, `docs/checklist.md` e `docs/adr/`: nenhuma ocorrência depois da retirada.

## Não alterado

- Seção "Plano de escala do banco", que não trata de autoscaling.
- Changelogs anteriores, que registram o histórico de quando a seção foi criada.
