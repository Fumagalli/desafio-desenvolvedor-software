# ADR 0010: Correção de lançamentos e dias passados

Status: Aceita, revisável com dado novo.

## Contexto

Um lançamento é registrado com uma data, que é a data local da loja informada pelo cliente (README, seção Decisões). Dias passados podem receber lançamentos, por atraso de digitação ou por lançamento retroativo legítimo. Dois pontos ficam em aberto: se um dia deve ser fechado para novos lançamentos, e como se corrige um lançamento já registrado.

O consolidado é uma projeção: cada evento `LancamentoRegistrado` atualiza o saldo do dia com um upsert (ADR 0004 e ADR 0008). Um lançamento em um dia passado altera o saldo desse dia, e a projeção converge quando o evento é consumido.

## Decisão

- Não há fechamento de dia nesta versão. Um dia aceita lançamento enquanto a data estiver na janela de aceitação.
- A data aceita fica entre 365 dias atrás e 1 dia à frente, em UTC, em relação à data do servidor. A regra está em `src/Lancamentos.Domain/Lancamento.cs`, nas constantes `DiasRetroativosMaximos` (365) e `DiasFuturosMaximos` (1), no commit `d0e712a`. Registro fora dessa janela responde 400, com a mensagem "Data deve estar entre 365 dias atrás e 1 dia à frente, em UTC." Os testes de domínio estão em `tests/Lancamentos.Domain.Tests/LancamentoTests.cs`.
- A correção de um lançamento já registrado é feita por novo lançamento de compensação, o estorno. Ele não altera nem apaga o original. O estorno fica em melhorias futuras, e não existe nesta versão.

## Alternativas descartadas nesta ADR

- Tabela de dias fechados, com rejeição de lançamento no serviço de Lançamentos. Ela daria controle formal sobre dias já conciliados, mas exige uma decisão de fechamento que a entrega ainda não define. Fica como evolução, para quando houver processo de fechamento contábil.
- Janela aberta, sem limite de data. Aceita qualquer data e deixa a projeção recalcular dias antigos sem limite. Descartada porque um erro de digitação em ano pode criar um dia arbitrário no consolidado.

## Consequências

- Um lançamento com data de 365 dias atrás altera o saldo desse dia no consolidado. Não há aviso de que o dia já passou, então quem consulta um saldo antigo pode vê-lo mudar.
- Sem fechamento, não há prova de que um dia estava fechado quando foi consultado. A auditoria de correções depende dos próprios lançamentos e de seus estornos.
- A janela de 365 dias atrás a 1 dia à frente limita o dano de um erro de data, mas não o elimina dentro dela.
- A reconciliação (README, seção Consolidado) detecta divergência entre o saldo e os lançamentos do dia consultado, então um lançamento retroativo aparece nela.
