# ADR 0003: RabbitMQ com MassTransit e Transactional Outbox

Status: Aceita, revisável com dado novo.

## Contexto

Cada lançamento registrado precisa chegar ao serviço de consolidação. A regra do negócio exige que o registro do lançamento não dependa da disponibilidade da consolidação (RNF1). Ao mesmo tempo, um lançamento gravado sem o evento correspondente deixaria o saldo errado.

O problema tem dois pontos:

1. Chamada síncrona do Lançamentos para o Consolidado acopla as duas disponibilidades.
2. Publicar o evento direto depois de gravar o lançamento cria uma janela em que a gravação ocorre e a publicação falha, ou o inverso.

## Decisão

- Usar RabbitMQ como broker de mensagens.
- Usar MassTransit como biblioteca de mensageria em .NET.
- Usar o padrão Transactional Outbox no serviço de Lançamentos: o evento é gravado na mesma transação do lançamento, em uma tabela de outbox, e publicado depois pelo MassTransit.
- O consumidor no Consolidado trata mensagens com reprocessamento e é idempotente, porque a entrega é pelo menos uma vez.

## Alternativas descartadas

- Chamada HTTP síncrona do Lançamentos para o Consolidado: acopla disponibilidade e viola RNF1.
- Publicar o evento direto sem outbox: deixa a janela entre gravação e publicação sem garantia.
- Apache Kafka: adequado a volumes muito maiores e a reprocessamento por log. Para o escopo do desafio, aumenta a operação local sem ganho comprovado.
- Azure Service Bus ou Amazon SQS: exigem conta na nuvem para executar o projeto. RabbitMQ roda em container local e atende ao requisito de execução local.

## Ganho

- Lançamentos continua operante quando o Consolidado está fora. As mensagens ficam na fila até o consumidor voltar.
- Nenhum lançamento confirmado fica sem evento correspondente.
- MassTransit fornece retentativas, filas de erro e integração com Entity Framework para o outbox.

## Consequências

- Entrega pelo menos uma vez: o consumidor precisa de chave de idempotência por lançamento.
- Há uma tabela de outbox e um processo de publicação, que entram nas migrações do serviço de Lançamentos.
- Latência entre o registro e a atualização do saldo consolidado é aceita e documentada como consistência eventual (ver ADR 0002).
- Docker Compose precisa subir o RabbitMQ para executar a aplicação.
- Sob escrita concorrente, o isolamento RepeatableRead padrão do outbox gerava erro 40001 e a entrega travava: 234 de 1000 eventos em 60 s, na medição da correção. O outbox passou a ReadCommitted com QueryDelay de 100 ms: 1000 de 1000 em 6 s, na mesma medição. Prova versionada: `tests/Lancamentos.IntegrationTests/OutboxSobConcorrenciaTests.cs`, commit `22e1288`. Trade-off: o banco é consultado cerca de 10 vezes por segundo, mesmo com o outbox ocioso. Nenhum dado se perdeu durante o defeito: os saldos das execuções travadas fecharam ao centavo depois da correção (relatado, sem arquivo versionado). O defeito apareceu num teste de jornada realista, e não num teste unitário.
