#!/usr/bin/env bash
# Simulação local de regras de autoscaling (o papel de KEDA/HPA ou ECS Service Auto Scaling em produção).
set -uo pipefail

SERVICO="consolidado-api"
MIN="${AUTOSCALER_MIN:-2}"
MAX="${AUTOSCALER_MAX:-4}"
RPS_POR_REPLICA="${AUTOSCALER_RPS_POR_REPLICA:-150}"
FILA_LIMITE="${AUTOSCALER_FILA_LIMITE:-100}"
INTERVALO="${AUTOSCALER_INTERVALO:-5}"
ESPERA_REDUCAO="${AUTOSCALER_ESPERA_REDUCAO:-30}"
STATUS="/status/autoscaler.json"
EVENTOS="/status/eventos.jsonl"

PROJETO=$(docker inspect -f '{{index .Config.Labels "com.docker.compose.project"}}' "$(hostname)")
COMPOSE=(docker compose -p "$PROJETO" -f /projeto/docker-compose.yml)

escrever_status() {
  jq -n --argjson replicas "$(replicas_atuais)" --argjson min "$MIN" --argjson max "$MAX" \
    --argjson rpsPorReplica "$RPS_POR_REPLICA" --argjson filaLimite "$FILA_LIMITE" \
    --argjson rps "$RPS" --argjson fila "$FILA" --arg decisao "$DECISAO" --arg em "$(date -Iseconds)" \
    --slurpfile eventos "$EVENTOS" \
    '{replicas:$replicas,replicasMin:$min,replicasMax:$max,rpsPorReplica:$rpsPorReplica,filaLimite:$filaLimite,requisicoesPorSegundo:$rps,mensagensNaFila:$fila,ultimaDecisao:$decisao,atualizadoEm:$em,eventos:($eventos|reverse|.[0:10])}' \
    > "$STATUS.tmp" && mv "$STATUS.tmp" "$STATUS"
}

registrar() {
  local mensagem="$1"
  echo "$(date -Iseconds) $mensagem"
  jq -cn --arg em "$(date -Iseconds)" --arg mensagem "$mensagem" '{em:$em,mensagem:$mensagem}' >> "$EVENTOS"
  tail -n 20 "$EVENTOS" > "$EVENTOS.tmp" && mv "$EVENTOS.tmp" "$EVENTOS"
}

replicas_atuais() {
  docker ps -q --filter "label=com.docker.compose.project=$PROJETO" \
    --filter "label=com.docker.compose.service=$SERVICO" --filter status=running | wc -l
}

escalar() {
  "${COMPOSE[@]}" up -d --no-deps --no-recreate --no-build --scale "$SERVICO=$1" "$SERVICO" >/dev/null 2>&1
}

requisicoes_totais() {
  curl -sf http://consolidado-gateway:8080/nginx_status | awk 'NR==3 {print $3}'
}

mensagens_na_fila() {
  curl -sf -u "${RABBITMQ_USER:-fluxocaixa}:${RABBITMQ_PASS:-fluxocaixa-local}" "http://rabbitmq:15672/api/queues/%2F/consolidado-lancamento-registrado" | jq -r '.messages // 0'
}

: > "$EVENTOS"
ATUAL=$(replicas_atuais)
[ "$ATUAL" -lt "$MIN" ] && escalar "$MIN" && ATUAL=$MIN
registrar "autoscaler iniciado: $ATUAL réplica(s), mínimo $MIN, máximo $MAX, $RPS_POR_REPLICA req/s por réplica, fila limite $FILA_LIMITE"

ANTERIOR=""
ABAIXO_DESDE=""
DECISAO="estável"
RPS=0
FILA=0

while sleep "$INTERVALO"; do
  TOTAL=$(requisicoes_totais)
  FILA=$(mensagens_na_fila)
  ATUAL=$(replicas_atuais)
  if ! [[ "$TOTAL" =~ ^[0-9]+$ && "$FILA" =~ ^[0-9]+$ ]]; then
    [ -n "$ANTERIOR" ] && registrar "métrica indisponível, mantendo $ATUAL réplica(s)"
    ANTERIOR=""
    DECISAO="métrica indisponível, mantendo $ATUAL réplica(s)"
    RPS=0
    [[ "$FILA" =~ ^[0-9]+$ ]] || FILA=0
    escrever_status
    continue
  fi
  if [ -z "$ANTERIOR" ]; then
    ANTERIOR=$TOTAL
    DECISAO="medindo a carga, mantendo $ATUAL réplica(s)"
    escrever_status
    continue
  fi
  RPS=$(( (TOTAL - ANTERIOR) / INTERVALO ))
  [ "$RPS" -lt 0 ] && RPS=0
  ANTERIOR=$TOTAL
  CAPACIDADE=$(( ATUAL * RPS_POR_REPLICA ))
  NECESSARIAS=$(( (RPS + RPS_POR_REPLICA - 1) / RPS_POR_REPLICA ))
  [ "$FILA" -gt "$FILA_LIMITE" ] && NECESSARIAS=$(( ATUAL + 1 ))
  [ "$NECESSARIAS" -lt "$MIN" ] && NECESSARIAS=$MIN
  [ "$NECESSARIAS" -gt "$MAX" ] && NECESSARIAS=$MAX

  if [ "$NECESSARIAS" -gt "$ATUAL" ]; then
    ABAIXO_DESDE=""
    DECISAO="subindo de $ATUAL para $NECESSARIAS: $RPS req/s contra capacidade de $CAPACIDADE, fila $FILA"
    registrar "$DECISAO"
    escalar "$NECESSARIAS"
  elif [ "$NECESSARIAS" -lt "$ATUAL" ]; then
    AGORA=$(date +%s)
    [ -z "$ABAIXO_DESDE" ] && ABAIXO_DESDE=$AGORA
    if [ $(( AGORA - ABAIXO_DESDE )) -ge "$ESPERA_REDUCAO" ]; then
      DECISAO="reduzindo de $ATUAL para $(( ATUAL - 1 )): $RPS req/s e fila $FILA por ${ESPERA_REDUCAO}s"
      registrar "$DECISAO"
      escalar $(( ATUAL - 1 ))
      ABAIXO_DESDE=""
    else
      DECISAO="carga baixa ($RPS req/s), aguardando $(( ESPERA_REDUCAO - (AGORA - ABAIXO_DESDE) ))s antes de reduzir"
    fi
  else
    ABAIXO_DESDE=""
    DECISAO="estável: $RPS req/s, capacidade $CAPACIDADE, fila $FILA"
  fi

  escrever_status
done
