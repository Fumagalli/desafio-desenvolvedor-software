# ADR 0004: Consolidado como projeção pré-calculada, com cache de saída e limite de taxa

Status: Aceita, revisável com dado novo.

## Contexto

O enunciado diz que o sistema de consolidação "chega a processar 50 chamadas por segundo, tolerando uma perda máxima de 5% dessas requisições" no pico (RNF2). O texto não separa leitura de ingestão. Esta ADR trata as duas partes com critérios distintos:

- Leitura: as requisições HTTP de consulta do saldo diário são o caminho em que a tolerância de 5% se aplica. A meta é taxa de falha abaixo de 5% a 50 req/s, medida com k6 com limiar `http_req_failed < 0.05`.
- Ingestão: os eventos de lançamento chegam ao Consolidado por fila. Aqui a meta é perda zero de evento, porque um evento perdido deixa o saldo errado.

Recalcular o saldo a cada consulta, somando os lançamentos do dia, faz o custo crescer com o volume e coloca o banco de lançamentos no caminho de leitura.

## Decisão

Ingestão:

- Os eventos de lançamento chegam por fila, com entrega pelo menos uma vez, retry e fila de mensagens mortas (DLQ) para mensagens que falham repetidamente. Nenhuma mensagem é descartada em silêncio.
- O consumidor do MassTransit processa mensagens com prefetch e concorrência configurados por medição.
- Cada atualização da projeção é um upsert atômico do saldo do dia, feito na mesma transação do registro de idempotência descrito na [ADR 0008](0008-idempotencia-do-consumidor.md).

Leitura:

- O Consolidado mantém uma projeção pré-calculada: uma linha de saldo por dia, atualizada a cada evento recebido. O sistema atende um único lojista por instância, premissa descrita na [ADR 0007](0007-um-lojista-por-instancia.md). Por isso a projeção não tem chave de lojista.
- A consulta lê a projeção, nunca a tabela de lançamentos.
- A resposta usa OutputCache do ASP.NET Core com TTL de 5 segundos, para absorver consultas repetidas ao mesmo dia.
- Um limitador de taxa com capacidade de 200 req/s e fila responde com HTTP 429 quando a fila estoura. Esse 429 é contabilizado como perda de requisição acima da capacidade, e não como falha do serviço.

## Alternativas descartadas

- Recalcular a cada consulta: custo cresce com o volume de lançamentos, e o pico de leitura encosta na capacidade do banco.
- Só cache, sem projeção: cada miss volta ao cálculo completo, e o pico de misses repete o problema.
- Réplica de leitura do banco de lançamentos: acopla o Consolidado ao banco dos Lançamentos, o que contraria a ADR 0002.
- Descartar eventos acima da capacidade de consumo: contradiz a meta de perda zero na ingestão.

## Ganho

- Leitura do saldo diário é uma busca por chave, independente do número de lançamentos.
- O OutputCache absorve leituras repetidas do mesmo dia sem tocar a projeção.
- O limitador de taxa protege o serviço contra picos acima da capacidade e torna a recusa observável por código de status.
- A perda zero de evento é garantida pela fila com retry e DLQ, e a idempotência evita dupla contagem.

## Consequências

- O saldo consolidado é eventual. O OutputCache pode servir um valor levemente defasado até a expiração.
- O OutputCache é local a cada instância. Com mais de uma instância, a consistência entre elas depende do TTL de 5 segundos, até a adoção de cache distribuído.
- As metas de RNF2 são propriedades a comprovar por medição. Nenhuma está medida ainda: a leitura depende de execução do k6 a 50 req/s, e a ingestão depende de teste de carga da fila. O item continua `pendente` na checklist até haver resultado registrado.
- Reconstrução da projeção a partir do histórico de eventos não é implementada nesta entrega. Entra como melhoria futura no README.
