# 2026-12-18 · correção da seção de capacidade: cache e iterações descartadas

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`, seção "Capacidade e quando escalar":
  - a introdução diz que a medição usa 365 datas de 2026 sorteadas ao acaso, o que reduz o acerto do cache de 5 s, e que a fração que chega ao banco não foi medida;
  - o item 3 de "Quando escalar" deixou de afirmar que cada requisição consulta o banco;
  - nota nova: acima de 300 req/s o gerador local descartou iterações (182 em 400 req/s, 212 em 600 req/s, 15 em 100 req/s), e a taxa real ficou em 389 e 593 req/s.

## Verificado nesta rodada

- `tests/carga/saldo-50rps.js`, linhas 9 a 12: `Math.floor(Math.random() * 365)` sobre 1º de janeiro de 2026.
- `dropped_iterations` nos `tests/carga/resultado/capacidade-*.json`: 15, 0, 0, 0, 182 e 212.
- `http_reqs.rate` nos mesmos arquivos: 99,5, 150, 200, 300, 388,9 e 593,0.

## Não medido

- Fração das requisições que chega ao banco com datas variadas.
