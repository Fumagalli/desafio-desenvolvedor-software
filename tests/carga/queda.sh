#!/usr/bin/env bash
# Mede a leitura do saldo a 50 req/s enquanto uma instância do Consolidado sofre queda abrupta.
# Uso: tests/carga/queda.sh <replicas> <arquivo-de-resumo>
set -euo pipefail

REPLICAS="${1:?informe o número de réplicas}"
RESUMO="${2:?informe o nome do arquivo de resumo}"
INICIO_DA_QUEDA=25
DURACAO_DA_QUEDA=5
export MSYS_NO_PATHCONV=1

falhar() { echo "PRÉ-CHECAGEM FALHOU: $1" >&2; exit 1; }

docker compose up -d --scale consolidado-api="$REPLICAS" >/dev/null
for _ in $(seq 1 30); do
  curl -sf -o /dev/null http://localhost:8082/health && break
  sleep 2
done

mapfile -t INSTANCIAS < <(docker compose ps -q --status running consolidado-api)
[ "${#INSTANCIAS[@]}" -eq "$REPLICAS" ] || falhar "esperava $REPLICAS instâncias rodando, há ${#INSTANCIAS[@]}"
CODIGO=$(curl -s -o /dev/null -w "%{http_code}" http://localhost:8082/health) || true
[ "$CODIGO" = "200" ] || falhar "gateway do Consolidado respondeu $CODIGO em /health"
ALVO="${INSTANCIAS[0]}"
echo "pré-checagem ok: $REPLICAS instância(s), alvo da queda ${ALVO:0:12}"

docker compose --profile carga run --rm --no-deps -e DATAS_VARIADAS=1 k6 \
  run --summary-export="/scripts/resultado/$RESUMO" /scripts/saldo-50rps.js &
K6=$!

sleep "$INICIO_DA_QUEDA"
EM_PE=$(docker compose ps -q --status running consolidado-api | wc -l)
[ "$EM_PE" -eq "$REPLICAS" ] || { kill "$K6"; falhar "réplicas mudaram durante a carga: $EM_PE"; }
docker kill "$ALVO" >/dev/null
[ "$(docker inspect -f '{{.State.Running}}' "$ALVO")" = "false" ] || { kill "$K6"; falhar "a queda não aconteceu"; }
echo "queda aplicada em $(date +%T)"
sleep "$DURACAO_DA_QUEDA"
docker start "$ALVO" >/dev/null
echo "instância religada em $(date +%T)"

wait "$K6" || true
docker compose up -d --scale consolidado-api=2 >/dev/null
