# 2026-12-18 · seção de capacidade e quando escalar

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`: seção "Capacidade e quando escalar", com a tabela de 100 a 600 req/s, o teto do limitador por instância, o que fazer ao escalar e o comando de reprodução com `--summary-export` por patamar.

## Verificado nesta rodada

- Commit `752230d` no histórico, com `tests/carga/resultado/capacidade-100.json` a `capacidade-600.json`.
- Tabela recalculada a partir dos arquivos: requisições, falha e p95 batem com a tabela da seção.
- Em 400 req/s, o check `status 429` tem 278 passes, igual ao número de falhas. Em 600 req/s, são 6118. Não há checks de 5xx nem de resposta vazia com falha.
- `src/Consolidado.Api/Program.cs`, linhas 29 a 33: `AddFixedWindowLimiter`, `PermitLimit = 200`, `Window = 1 s`, `QueueLimit = 100`.
- `tests/carga/saldo-50rps.js` lê `RATE`, `DURACAO`, `MAX_VUS` e `DATAS_VARIADAS`.

## Corrige o comando passado

- O serviço `k6` do compose tem `--summary-export` fixo em `resumo.json`. Por isso o comando da seção passa `run --summary-export=/scripts/resultado/capacidade-<rate>.json` depois do nome do serviço, o que sobrescreve o comando padrão.

## Não medido

- CPU dos contêineres: não registrada nesta medição. A causa do teto é o limitador configurado, não um limite de hardware.
- Ambiente-alvo: a medição foi feita numa máquina de desenvolvimento, com o gerador de carga no mesmo host.
