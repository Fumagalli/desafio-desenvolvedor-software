# ADR 0004: Consolidado como projeção pré-calculada e cache de leitura

Status: Aceita, revisável com dado novo.

## Contexto

O enunciado diz que o sistema de consolidação "chega a processar 50 chamadas por segundo, tolerando uma perda máxima de 5% dessas requisições" no pico (RNF2). O texto não diz se as chamadas são de leitura do saldo ou de ingestão de eventos. Esta ADR adota as duas interpretações e cobre as duas:

- Leitura: 50 requisições por segundo ao endpoint de consulta do saldo diário, com taxa de erro abaixo de 5%.
- Ingestão: 50 eventos de lançamento por segundo consumidos pelo Consolidado, sem perda acima de 5% das mensagens.

Recalcular o saldo a cada consulta, somando os lançamentos do dia, faz o custo crescer com o volume e coloca o banco de lançamentos no caminho de leitura.

## Decisão

- O Consolidado mantém uma projeção pré-calculada: uma linha de saldo por dia, atualizada a cada evento de lançamento recebido. O sistema atende um único lojista, então a projeção não tem chave de lojista.
- Leitura: a consulta lê a projeção, nunca a tabela de lançamentos. Uma camada de cache de leitura fica na frente da consulta. A primeira implementação usa cache em memória do serviço.
- Ingestão: o consumidor do MassTransit processa mensagens com prefetch e concorrência configurados por medição. Cada atualização da projeção é um upsert atômico do saldo do dia.
- Idempotência: uma tabela de mensagens processadas tem o `LancamentoId` como chave primária. O insert nessa tabela e o upsert do saldo ocorrem na mesma transação. Se o insert falhar por chave duplicada, o evento já foi aplicado e a mensagem é descartada sem alterar o saldo.

## Alternativas descartadas

- Recalcular a cada consulta: custo cresce com o volume de lançamentos, e o pico de leitura encosta na capacidade do banco.
- Só cache, sem projeção: cada miss volta ao cálculo completo, e o pico de misses repete o problema.
- Réplica de leitura do banco de lançamentos: acopla o Consolidado ao banco dos Lançamentos, o que contraria a ADR 0002.
- Deduplicação só em memória: perde o controle após reinício do processo, e a mensagem repetida alteraria o saldo.

## Ganho

- Leitura do saldo diário é uma busca por chave, independente do número de lançamentos.
- O cache absorve leituras repetidas do mesmo dia.
- Eventos repetidos não alteram o saldo, porque a idempotência é garantida pela transação com a tabela de mensagens processadas.

## Consequências

- O saldo consolidado é eventual. O cache pode servir um valor levemente defasado até a expiração ou a atualização.
- A taxa de erro abaixo de 5% a 50 requisições por segundo, e a perda abaixo de 5% a 50 eventos por segundo, são propriedades a comprovar por medição. Nenhuma das duas está medida ainda; o item continua `pendente` na checklist até haver teste de carga com resultado registrado.
- Reconstrução da projeção a partir do histórico de eventos não é implementada nesta entrega. Entra como melhoria futura no README.
