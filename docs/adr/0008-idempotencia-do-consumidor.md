# ADR 0008: Idempotência do consumidor por tabela de mensagens processadas

Status: Aceita, revisável com dado novo.

## Contexto

A entrega de eventos é pelo menos uma vez (ADR 0003 e ADR 0004). Uma mesma mensagem pode chegar mais de uma vez, por retentativa ou por reentrega após falha. Se o upsert do saldo somar o valor a cada recebimento, o saldo fica errado. A idempotência precisa sobreviver a reinício do processo e a falhas entre o upsert e a confirmação da mensagem.

## Decisão

- Uma tabela `mensagens_processadas` registra cada `LancamentoId` já aplicado. A coluna `lancamento_id` é a chave primária.
- Para cada mensagem, na mesma transação do upsert do saldo do dia:
  1. Executa `INSERT INTO mensagens_processadas (lancamento_id) VALUES (...) ON CONFLICT (lancamento_id) DO NOTHING`.
  2. Verifica o número de linhas afetadas.
  3. Se for zero, o evento já foi aplicado: a transação encerra sem alterar o saldo.
  4. Se for um, executa o upsert do saldo do dia e confirma a transação.
- Se a transação falhar, nada é gravado, e a mensagem volta à fila para nova tentativa.

## Alternativas descartadas

- Deduplicação só em memória: perde o controle após reinício do processo, e a mensagem repetida alteraria o saldo.
- Verificar existência com `SELECT` antes do insert: há janela entre a verificação e a gravação, em que duas instâncias processam o mesmo evento.
- Recursos de inbox da própria biblioteca de mensageria: poderiam ser usados, mas deixam o mecanismo fora do código deste projeto, o que dificulta explicar e testar a garantia no desafio.

## Ganho

- A garantia está no banco, na mesma transação do saldo, e sobrevive a reinício.
- O comando `ON CONFLICT DO NOTHING` é atômico. Não depende de verificação prévia.
- O mecanismo é explícito e testável com dois recebimentos da mesma mensagem.

## Consequências

- A tabela cresce com o número de lançamentos. Uma política de retenção ou arquivamento fica como melhoria futura.
- O teste de idempotência precisa cobrir o caso de dois recebimentos da mesma mensagem e o caso de falha no meio da transação.
