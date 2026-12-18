# 2026-12-18 · jornada de caixas, escrita e consistência

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`, seção "Capacidade e quando escalar": subseção "Leitura" e subseção nova "Jornada de caixas, escrita e consistência", com a tabela de quatro cenários, a explicação da conferência do saldo e a leitura contra a estimativa de pico.
- `docs/checklist.md`: linha de ingestão sob carga com 100 caixas, 48 lançamentos por segundo, 0,00% de falha e saldo conferido ao centavo, abaixo dos 50 por segundo da meta.

## Verificado nesta rodada

- Commit `fa1a723` no histórico, com `tests/carga/caixas.js`, `tests/carga/caixas.sh` e os arquivos `caixas-20`, `caixas-50`, `caixas-100` e `caixas-pico-hipermercado`.
- Iterações: 452, 1142, 2290 e 45, iguais às da tabela.
- Taxa de iterações do k6: 9,48, 23,88, 47,99 e 0,21 por segundo. A taxa de 48 por segundo é a do k6, e não a divisão de 2290 por 45 s.
- Falha do POST: zero em todos os cenários. Checks `lançamento 201`: todos passaram.
- Limiar do script: p95 do POST abaixo de 500 ms e falha igual a zero.
- Saldo conferido, recalculado como `centavos_credito_aceitos` menos `centavos_debito_aceitos`: 37.551,86; 137.325,00; 282.890,34; 17.342,17. Batem com os valores informados.
- Caixas-5 da rodada anterior à correção do outbox: fora da tabela.

## Não verificado

- Os valores do saldo consolidado lidos da API: foram informados pelo coordenador, e a conferência feita aqui é sobre a soma dos contadores.
- O tempo para o saldo fechar (0 a 1 s): registro do script, não versionado.
- A causa do p95 mais alto no pico: hipótese, com poucas requisições e conexões frias.
- Fila acumulada no consumidor: o script não registra a profundidade da fila. A afirmação de que o consumidor processou tudo sem fila acumulada é relato do coordenador, sem registro versionado.
- A meta de 50 por segundo do enunciado é do sistema de consolidação. A medição de 100 caixas é de ingestão, com 48 lançamentos por segundo.
