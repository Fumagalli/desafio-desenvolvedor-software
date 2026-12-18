# 2026-12-18 · README e checklist fechados com a medição de queda e o trace

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`:
  - entregas adicionais com status final: painel e observabilidade entregues, réplicas entregues no commit `ee64017`;
  - trace do Jaeger como verificado, relatado pelo coordenador, com a descrição dos 9 spans e a nota de que o arquivo não foi versionado;
  - seção RNF2 com o teste de queda: 23,58% com uma instância (700 de 2969), 0,00% com duas réplicas (0 de 3000), e o comando `tests/carga/queda.sh` com a nota de Git Bash, WSL ou Linux;
  - a explicação de que os 700 erros equivalem a cerca de 14 s de falha, com a causa provável marcada como hipótese;
  - dois caminhos até o Consolidado, pelo gateway em `:8082` e pelo nginx do painel em `:8080/api/consolidado/`;
  - item de queda retirado da seção "Não medido ainda" e réplicas e trace retirados das melhorias futuras.
- `docs/adr/0004-consolidado-projecao-e-cache.md`: medição de queda no lugar da descrição de teste sem resultado.
- `docs/checklist.md`: RNF2 de leitura marcado como atendido com os três cenários; painel, observabilidade e réplicas marcados como atendidos.

## Verificado nesta rodada

- Commit `ee64017` no histórico, com `docker-compose.yml`, `infra/nginx/*`, `infra/painel.Dockerfile`, `tests/carga/queda.sh` e os dois resumos de queda.
- `tests/carga/resultado/resumo-queda-1-instancia.json`: 2969 requisições, falha de 23,58%, p95 de 1001 ms.
- `tests/carga/resultado/resumo-queda-2-replicas.json`: 3000 requisições, falha de 0%, p95 de 4,16 ms.
- Os números do coordenador diferem em duas casas: 23,57% e 4,15 ms. O README usa os valores dos arquivos.
- `tests/carga/queda.sh` lido: pré-checagem, queda com `docker kill` e pausa de 5 s.

## Pendente

- Arquivo do trace no Jaeger, se for necessário versionar a evidência.
- Tabela de capacidade de 100 a 600 req/s, que o coordenador está medindo.

## Não alterado

- Código em `src/` e `tests/`, além dos arquivos já commitados em `ee64017`.
