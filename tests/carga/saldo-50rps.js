import http from 'k6/http';
import { check } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:8082';
const DATA = __ENV.DATA || new Date().toISOString().slice(0, 10);
const DATAS_VARIADAS = __ENV.DATAS_VARIADAS === '1';

function dataDaRequisicao() {
  if (!DATAS_VARIADAS) {
    return DATA;
  }
  const dia = new Date(Date.UTC(2026, 0, 1) + Math.floor(Math.random() * 365) * 86400000);
  return dia.toISOString().slice(0, 10);
}

export const options = {
  scenarios: {
    pico: {
      executor: 'constant-arrival-rate',
      rate: Number(__ENV.RATE || 50),
      timeUnit: '1s',
      duration: __ENV.DURACAO || '60s',
      preAllocatedVUs: 20,
      maxVUs: Number(__ENV.MAX_VUS || 100),
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.05'],
    http_req_duration: ['p(95)<500'],
  },
};

export default function () {
  const res = http.get(`${BASE_URL}/saldos/${dataDaRequisicao()}`);
  check(res, {
    'status 200': (r) => r.status === 200,
    'status 429': (r) => r.status === 429,
    'status 5xx': (r) => r.status >= 500,
    'sem resposta': (r) => r.status === 0,
  });
}
