import { chromium } from 'playwright';
import { writeFileSync } from 'node:fs';

const base = process.env.PAINEL_URL ?? 'http://localhost:8080';
const dia = process.env.DIA_VAZIO ?? new Date(Date.now() - 2 * 86400000).toISOString().slice(0, 10);
const resultado = { base, dia, executadoEm: new Date().toISOString(), verificacoes: [] };
const registrar = (nome, ok, detalhe) => resultado.verificacoes.push({ nome, ok, detalhe });

const navegador = await chromium.launch();
const pagina = await navegador.newPage();
const corpos = [];
pagina.on('request', (r) => { if (r.method() === 'POST') corpos.push(r.postData()); });
const execucoes = [];
await pagina.exposeFunction('__xss', () => execucoes.push(Date.now()));

await pagina.goto(base, { waitUntil: 'networkidle' });
await pagina.waitForTimeout(2500);

const antesDoTeto = corpos.length;
await pagina.fill('#valor', '1000000.01');
await pagina.fill('#descricao', 'teto');
await pagina.click('button[type=submit]');
await pagina.waitForTimeout(1500);
const mensagemTeto = (await pagina.innerText('body')).includes('1.000.000,00');
registrar('teto recusado sem enviar', corpos.length === antesDoTeto && mensagemTeto, { postsEnviados: corpos.length - antesDoTeto, mensagemExibida: mensagemTeto });

const payload = `<img src=x onerror="window.__xss()"><script>window.__xss()</script>xss-${Date.now()}`;
await pagina.fill('#data', dia);
await pagina.fill('#dia', dia);
await pagina.fill('#valor', '12.34');
await pagina.fill('#descricao', payload);
await pagina.click('button[type=submit]');
await pagina.waitForTimeout(7000);
const corpo = JSON.parse(corpos.at(-1) ?? '{}');
registrar('origem painel no corpo do POST', corpo.origem === 'painel', { origem: corpo.origem });
const visivel = (await pagina.innerText('body')).includes(payload);
registrar('descrição com HTML exibida como texto e sem execução', visivel && execucoes.length === 0, { exibidaComoTexto: visivel, execucoes: execucoes.length });

const diaCheio = process.env.DIA_CHEIO;
if (diaCheio) {
  await pagina.fill('#dia', diaCheio);
  await pagina.waitForTimeout(6000);
  const status = async () => (await pagina.innerText('[data-testid=resumo-paginacao]')).trim();
  const botao = (nome) => pagina.locator(nome === 'Anterior' ? '[data-testid=pagina-anterior]' : '[data-testid=pagina-proxima]');
  const primeira = await status();
  const anteriorDesabilitado = await botao('Anterior').isDisabled();
  await botao('Próxima').click();
  await pagina.waitForTimeout(1500);
  const segunda = await status();
  await pagina.waitForTimeout(6000);
  const aposRefresh = await status();
  registrar('paginação no painel', /^Mostrando 1[–-]50 de \d+/.test(primeira) && anteriorDesabilitado && /^Mostrando 51[–-]/.test(segunda) && aposRefresh === segunda, { primeira, anteriorDesabilitado, segunda, aposRefresh });
}

await navegador.close();
const saida = `resultado/painel-${resultado.executadoEm.replace(/[:.]/g, '-')}.json`;
writeFileSync(saida, JSON.stringify(resultado, null, 2));
const falhas = resultado.verificacoes.filter((v) => !v.ok);
process.stdout.write(`${JSON.stringify(resultado.verificacoes)}\n${saida}\n`);
process.exit(falhas.length === 0 ? 0 : 1);
