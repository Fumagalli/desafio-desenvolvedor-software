# 2026-12-18 · índice enxuto das entregas adicionais e itens sem commit rebaixados

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`:
  - seção Entregas adicionais virou índice curto, com um item por entrega e link para o detalhe;
  - painel, observabilidade, réplicas e reprocessamento com o status real. Observabilidade: instrumentação presente, trace não verificado nesta entrega;
  - o serviço `painel` e a porta `16686` do Jaeger estão no `docker-compose.yml` em alteração, sem commit;
  - melhorias futuras ganharam o trace ponta a ponta e as réplicas, caso não saiam até a entrega.

## Verificado nesta rodada

- `README.md`: linhas do índice, da seção de painel e da seção de observabilidade lidas antes da edição.

## Pendente

- Commit do `docker-compose.yml` e de `infra/`. Sem ele, painel, Jaeger e réplicas não existem no repositório.
- Até o congelamento, decidir entre verificar o trace ou rebaixá-lo para melhoria futura. As melhorias já o registram.

## Não alterado

- Código em `src/` e `tests/`.
- Compose e `infra/`, que entram em commit separado.
