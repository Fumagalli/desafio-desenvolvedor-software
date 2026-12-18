import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter } from 'k6/metrics';

const LANCAMENTOS = __ENV.LANCAMENTOS_URL || 'http://lancamentos-api:8080';
const CONSOLIDADO = __ENV.CONSOLIDADO_URL || 'http://consolidado-gateway:8080';
const DATA = __ENV.DATA || new Date().toISOString().slice(0, 10);
const CAIXAS = Number(__ENV.CAIXAS || 20);

const centavosDeCredito = new Counter('centavos_credito_aceitos');
const centavosDeDebito = new Counter('centavos_debito_aceitos');

export const options = {
  scenarios: {
    caixas: {
      executor: 'constant-vus',
      vus: CAIXAS,
      duration: __ENV.DURACAO || '60s',
    },
  },
  thresholds: {
    'http_req_failed{operacao:lancar}': ['rate==0'],
    'http_req_duration{operacao:lancar}': ['p(95)<500'],
  },
};

export default function () {
  const credito = Math.random() < 0.6;
  const centavos = 100 + Math.floor(Math.random() * 99900);
  const corpo = JSON.stringify({
    tipo: credito ? 'Credito' : 'Debito',
    valor: centavos / 100,
    data: DATA,
    descricao: `caixa ${__VU}`,
  });
  const lancamento = http.post(`${LANCAMENTOS}/lancamentos`, corpo, {
    headers: { 'Content-Type': 'application/json' },
    tags: { operacao: 'lancar' },
  });
  if (check(lancamento, { 'lançamento 201': (r) => r.status === 201 })) {
    (credito ? centavosDeCredito : centavosDeDebito).add(centavos);
  }

  http.get(`${LANCAMENTOS}/lancamentos?data=${DATA}&tamanho=50`, { tags: { operacao: 'listar' } });
  http.get(`${CONSOLIDADO}/saldos/${DATA}`, { tags: { operacao: 'saldo' } });

  const pausaMinima = Number(__ENV.PAUSA_MIN || 1);
  const pausaMaxima = Number(__ENV.PAUSA_MAX || 3);
  sleep(pausaMinima + Math.random() * (pausaMaxima - pausaMinima));
}
