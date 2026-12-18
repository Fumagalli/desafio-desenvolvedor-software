import http from 'k6/http';
import { check } from 'k6';

const LANCAMENTOS = __ENV.LANCAMENTOS_URL || 'http://lancamentos-api:8080';
const CONSOLIDADO = __ENV.CONSOLIDADO_URL || 'http://consolidado-gateway:8080';
const DATA = __ENV.DATA || new Date().toISOString().slice(0, 10);
const LANCAMENTOS_POR_LOJA = Number(__ENV.LANCAMENTOS_POR_LOJA || 1);
const LEITURAS_POR_LOJA = Number(__ENV.LEITURAS_POR_LOJA || 4);
const PATAMARES = (__ENV.LOJAS || '30,40,60').split(',').map(Number);
const DURACAO_PATAMAR = __ENV.DURACAO_PATAMAR || '60s';

function estagios(porLoja) {
  const lista = PATAMARES.map((lojas) => ({ target: lojas * porLoja, duration: DURACAO_PATAMAR }));
  lista.push({ target: 0, duration: '10s' });
  return lista;
}

export const options = {
  scenarios: {
    lancamentos: {
      executor: 'ramping-arrival-rate',
      startRate: 0,
      timeUnit: '1s',
      preAllocatedVUs: 50,
      maxVUs: 400,
      stages: estagios(LANCAMENTOS_POR_LOJA),
      exec: 'lancar',
    },
    leituras: {
      executor: 'ramping-arrival-rate',
      startRate: 0,
      timeUnit: '1s',
      preAllocatedVUs: 50,
      maxVUs: 400,
      stages: estagios(LEITURAS_POR_LOJA),
      exec: 'ler',
    },
  },
  thresholds: {
    'http_req_failed{operacao:lancar}': ['rate<0.01'],
    'http_req_failed{operacao:ler}': ['rate<0.05'],
  },
};

export function lancar() {
  const credito = Math.random() < 0.6;
  const corpo = JSON.stringify({
    tipo: credito ? 'Credito' : 'Debito',
    valor: (100 + Math.floor(Math.random() * 99900)) / 100,
    data: DATA,
  });
  const resposta = http.post(`${LANCAMENTOS}/lancamentos`, corpo, {
    headers: { 'Content-Type': 'application/json' },
    tags: { operacao: 'lancar' },
  });
  check(resposta, { 'lançamento 201': (r) => r.status === 201 });
}

export function ler() {
  const resposta = http.get(`${CONSOLIDADO}/saldos/${DATA}`, { tags: { operacao: 'ler' } });
  check(resposta, { 'saldo 200': (r) => r.status === 200 });
}
