import http from 'k6/http';
import { check } from 'k6';

const LANCAMENTOS = __ENV.LANCAMENTOS_URL || 'http://localhost:8081';
const CONSOLIDADO = __ENV.CONSOLIDADO_URL || 'http://localhost:8082';
const DATA = __ENV.DATA || new Date().toISOString().slice(0, 10);
const DURACAO = __ENV.DURACAO || '30s';

export const options = {
  scenarios: {
    leituras: {
      executor: 'constant-arrival-rate',
      rate: 20,
      timeUnit: '1s',
      duration: DURACAO,
      preAllocatedVUs: 10,
      maxVUs: 40,
      exec: 'ler',
    },
    lancamentos: {
      executor: 'constant-arrival-rate',
      rate: 5,
      timeUnit: '1s',
      duration: DURACAO,
      preAllocatedVUs: 5,
      maxVUs: 20,
      exec: 'lancar',
    },
  },
  thresholds: {
    http_req_duration: ['p(95)<200'],
    http_req_failed: ['rate<0.01'],
  },
};

export function ler() {
  const res = http.get(`${CONSOLIDADO}/saldos/${DATA}`);
  check(res, { 'saldo respondeu 200': (r) => r.status === 200 });
}

export function lancar() {
  const corpo = JSON.stringify({ tipo: 'Credito', valor: 1.0, data: DATA, descricao: 'smoke de CI' });
  const res = http.post(`${LANCAMENTOS}/lancamentos`, corpo, {
    headers: { 'Content-Type': 'application/json' },
  });
  check(res, { 'lançamento respondeu 201': (r) => r.status === 201 });
}
