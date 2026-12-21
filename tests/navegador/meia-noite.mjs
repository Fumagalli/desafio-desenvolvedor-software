import { chromium } from 'playwright';
import { writeFileSync } from 'node:fs';

const base = process.env.PAINEL_URL ?? 'http://localhost:8080';
const MARGEM_SEGUNDOS = 120;
const simulado = process.env.RELOGIO === 'simulado';
let deslocamento = 0;
const agora = () => new Date(Date.now() + deslocamento);

const partes = (fuso, instante = agora()) => Object.fromEntries(
  new Intl.DateTimeFormat('en-CA', {
    timeZone: fuso, year: 'numeric', month: '2-digit', day: '2-digit',
    hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23',
  }).formatToParts(instante).map((p) => [p.type, p.value]),
);
const dataEm = (fuso, instante) => {
  const p = partes(fuso, instante);
  return `${p.year}-${p.month}-${p.day}`;
};
const segundosAteMeiaNoite = (fuso) => {
  const p = partes(fuso);
  return 86400 - (Number(p.hour) * 3600 + Number(p.minute) * 60 + Number(p.second));
};

const [escolhido] = Intl.supportedValuesOf('timeZone')
  .map((nome) => ({ nome, faltam: segundosAteMeiaNoite(nome) }))
  .filter(({ faltam }) => faltam >= MARGEM_SEGUNDOS)
  .sort((a, b) => a.faltam - b.faltam);
const fuso = process.env.FUSO ?? (simulado ? 'America/Sao_Paulo' : escolhido.nome);
if (simulado) deslocamento = (segundosAteMeiaNoite(fuso) - 20) * 1000;
const vespera = dataEm(fuso);
const seguinte = dataEm(fuso, new Date(agora().getTime() + segundosAteMeiaNoite(fuso) * 1000 + 1000));
const dataManual = dataEm(fuso, new Date(agora().getTime() - 3 * 86400000));

const resultado = { base, relogio: simulado ? 'simulado' : 'real', fuso, vespera, seguinte, iniciadoEm: new Date().toISOString(), verificacoes: [] };
const registrar = (nome, ok, detalhe) => resultado.verificacoes.push({ nome, ok, detalhe });

const navegador = await chromium.launch();
const contexto = await navegador.newContext({ timezoneId: fuso });
if (simulado) await contexto.clock.install({ time: agora() });
const intocada = await contexto.newPage();
const comEscolha = await contexto.newPage();
const preenchida = await contexto.newPage();
for (const pagina of [intocada, comEscolha, preenchida]) {
  await pagina.goto(base, { waitUntil: 'networkidle' });
  await pagina.waitForSelector('#data');
}
await comEscolha.fill('#data', dataManual);
await comEscolha.locator('#data').blur();
await preenchida.fill('#valor', '1.23');
await preenchida.fill('#descricao', 'preenchido antes da virada');
await preenchida.locator('#descricao').blur();

const antes = await intocada.inputValue('#data');
registrar('antes da meia-noite, a data padrão é a véspera', antes === vespera, { data: antes });

process.stdout.write(`fuso ${fuso}: meia-noite em ${segundosAteMeiaNoite(fuso)} s\n`);
while (dataEm(fuso) === vespera) await intocada.waitForTimeout(500);
await intocada.waitForTimeout(3000);

const depois = await intocada.inputValue('#data');
registrar('depois da meia-noite, a data padrão muda sozinha', depois === seguinte, { data: depois, lidoEm: agora().toISOString() });

const mantida = await comEscolha.inputValue('#data');
registrar('data escolhida pelo usuário não muda na virada', mantida === dataManual, { escolhida: dataManual, data: mantida });

const exibida = await preenchida.inputValue('#data');
const resposta = preenchida.waitForResponse((r) => r.request().method() === 'POST' && r.url().includes('/lancamentos'));
await preenchida.click('button[type=submit]');
const post = await resposta;
const enviada = JSON.parse(post.request().postData() ?? '{}').data;
registrar('formulário preenchido antes da virada envia a data que mostra', post.status() === 201 && enviada === exibida, { status: post.status(), exibida, enviada });

await navegador.close();
const saida = `resultado/meia-noite-${resultado.iniciadoEm.replace(/[:.]/g, '-')}.json`;
writeFileSync(saida, `${JSON.stringify(resultado, null, 2)}\n`);
process.stdout.write(`${JSON.stringify(resultado.verificacoes, null, 1)}\n${saida}\n`);
process.exit(resultado.verificacoes.every((v) => v.ok) ? 0 : 1);
