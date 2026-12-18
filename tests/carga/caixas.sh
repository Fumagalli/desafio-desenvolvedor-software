#!/usr/bin/env bash
# Simula caixas lançando, listando e consultando o saldo, e confere se o saldo consolidado fecha
# com a soma dos lançamentos aceitos.
# Uso: tests/carga/caixas.sh <caixas> <data-sem-lancamentos> <duracao> <pausa-min-s> <pausa-max-s> <resumo>
# A data precisa estar na janela aceita (até 365 dias atrás e 1 dia à frente, em UTC): use uma data passada sem lançamentos.
set -euo pipefail

CAIXAS="${1:?caixas}"; DATA="${2:?data}"; DURACAO="${3:?duracao}"
PAUSA_MIN="${4:?pausa minima}"; PAUSA_MAX="${5:?pausa maxima}"; RESUMO="${6:?resumo}"
export MSYS_NO_PATHCONV=1

falhar() { echo "PRÉ-CHECAGEM FALHOU: $1" >&2; exit 1; }
saldo() { curl -s "http://localhost:8082/saldos/$DATA" | python -c 'import json,sys;print("%.2f" % json.load(sys.stdin)["saldo"])'; }

[ "$(docker compose ps -q --status running consolidado-api | wc -l)" -eq 2 ] || falhar "o Consolidado não está com 2 réplicas"
[ "$(docker compose ps -q --status running lancamentos-api | wc -l)" -eq 1 ] || falhar "lancamentos-api fora do ar"
HOJE=$(date -u +%F)
MINIMO=$(date -u -d "$HOJE -365 days" +%F); MAXIMO=$(date -u -d "$HOJE +1 day" +%F)
[[ ! "$DATA" < "$MINIMO" && ! "$DATA" > "$MAXIMO" ]] || falhar "a data $DATA está fora da janela aceita ($MINIMO a $MAXIMO)"
[ "$(saldo)" = "0.00" ] || falhar "a data $DATA já tem lançamentos"
PENDENTES=$(docker compose exec -T db-lancamentos psql -U postgres -d lancamentos -tAc 'select count(*) from "OutboxMessage"')
[ "$PENDENTES" -eq 0 ] || falhar "há $PENDENTES mensagens pendentes no outbox"
echo "pré-checagem ok: $CAIXAS caixas em $DATA por $DURACAO"

docker compose --profile carga run --rm --no-deps \
  -e CAIXAS="$CAIXAS" -e DATA="$DATA" -e DURACAO="$DURACAO" -e PAUSA_MIN="$PAUSA_MIN" -e PAUSA_MAX="$PAUSA_MAX" \
  k6 run --summary-export="/scripts/resultado/$RESUMO" /scripts/caixas.js \
  | grep -E "lançamento 201|http_req_failed\{operacao:lancar\}|http_req_duration\{operacao:lancar\}|p\(95\)|rate==0|iterations\.\." || true

ESPERADO=$(python -c "
import json
m = json.load(open('tests/carga/resultado/$RESUMO', encoding='utf-8'))['metrics']
credito = m.get('centavos_credito_aceitos', {}).get('count', 0)
debito = m.get('centavos_debito_aceitos', {}).get('count', 0)
print('%.2f' % ((credito - debito) / 100))")

INICIO=$(date +%s)
for _ in $(seq 1 60); do
  [ "$(saldo)" = "$ESPERADO" ] && break
  sleep 1
done
ATUAL=$(saldo)
if [ "$ATUAL" = "$ESPERADO" ]; then
  echo "SALDO FECHOU: $ATUAL em $(( $(date +%s) - INICIO ))s após o fim da carga"
else
  echo "SALDO NÃO FECHOU: esperado $ESPERADO, consolidado $ATUAL após 60s" >&2
  exit 1
fi
