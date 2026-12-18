# 2026-12-18 · volume de referência, evolução de autoscaling e plano de escala do banco

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`:
  - seção "Volume de referência (estimativa)": premissas de uma loja, média de 0,3 lançamento por segundo, pico de cerca de 1 por segundo, e a projeção de 300 lojas fora do escopo pela ADR 0007;
  - nota de que `lancamentos` tem uma linha por lançamento e `saldo_diario` tem uma linha por dia;
  - seção "Evolução: autoscaling (plano, não medido)": KEDA na escrita, HPA na leitura, janela de estabilização no scale-down;
  - seção "Plano de escala do banco (plano, não medido)": declara que o limite do banco não foi medido, e lista PgBouncer, réplica de leitura, vertical, upsert em lote e particionamento.
- `docs/adr/0003-rabbitmq-masstransit-outbox.md`: o banco é consultado cerca de 10 vezes por segundo com o outbox ocioso, e nenhum dado se perdeu durante o defeito, segundo o relato da medição.

## Verificado nesta rodada

- `src/Consolidado.Infrastructure/ConsolidadoDbContext.cs`, linha 13: `ToTable("saldo_diario")`, com chave na data (linha 14).
- `src/Lancamentos.Infrastructure/LancamentosDbContext.cs`, linha 18: `ToTable("lancamentos")`.
- Premissas recalculadas: 40 caixas com venda a cada 2 min dão 21600 por dia e 0,33 por segundo; a cada 2,5 min, 17280 por dia e 0,27 por segundo; a cada 3 min, 14400 por dia.

## Não verificado

- A referência externa de mercado sobre hipermercados com mais de 30 checkouts não foi lida nesta entrega.
- O pico de 1 lançamento por segundo é premissa, não derivada.
- Os saldos das execuções travadas, de 2030-01-02 e 2030-01-03, são relatados pela medição de jornada, sem arquivo versionado.

## Não medido

- O limite do banco. Gerador e banco na mesma máquina mediriam a máquina.
