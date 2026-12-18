# ADR 0004: Consolidado como projeção pré-calculada e cache de leitura

Status: Aceita, revisável com dado novo.

## Contexto

O relatório de saldo diário consolidado é consultado com frequência. O enunciado indica pico de 50 chamadas por segundo no sistema de consolidação e tolerância de perda de até 5% dessas requisições (RNF2). Recalcular o saldo a cada consulta, somando todos os lançamentos do período, faz o custo crescer com o volume de lançamentos e transforma cada consulta em uma leitura pesada no banco.

## Decisão

- O Consolidado mantém uma projeção pré-calculada: uma linha de saldo por dia e por lojista, atualizada a cada evento de lançamento recebido.
- A consulta lê a projeção, nunca a tabela de lançamentos.
- Uma camada de cache de leitura fica na frente da consulta. A primeira implementação usa cache em memória do serviço, e a troca por um cache distribuído fica como evolução se houver mais de uma instância.
- Eventos repetidos não alteram o saldo duas vezes: a atualização da projeção é idempotente.

## Alternativas descartadas

- Recalcular a cada consulta: custo cresce com o volume, e o pico de 50 chamadas por segundo encosta na capacidade do banco.
- Só cache, sem projeção: cada miss volta ao cálculo completo, e o pico de chamadas em miss repete o problema.
- Réplica de leitura do banco de lançamentos: acopla o Consolidado ao banco dos Lançamentos, o que contraria a ADR 0002.

## Ganho

- Leitura do saldo diário é uma busca por chave, independente do número de lançamentos.
- O cache absorve o pico de leituras repetidas do mesmo dia.
- A perda de até 5% é tolerada porque a projeção é reconstruível a partir dos eventos.

## Consequências

- O saldo consolidado é eventual. O cache pode servir um valor levemente defasado até a expiração ou a atualização.
- A projeção precisa de estratégia de reconstrução a partir dos eventos, se houver perda de dados no Consolidado. Isso entra como melhoria futura no README.
- O teste de carga para comprovar os 50 chamadas por segundo ainda não existe. A evidência de RNF2 depende de medição, e até lá o item fica `pendente` na checklist.
