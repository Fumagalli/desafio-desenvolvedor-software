# ADR 0002: Dois serviços separados, com banco por serviço

Status: Aceita, revisável com dado novo.

## Contexto

O sistema tem duas responsabilidades com ritmos e requisitos diferentes:

- Lançamentos: registra créditos e débitos. Precisa continuar operante mesmo quando a consolidação falha (RNF1 do enunciado).
- Consolidado: calcula o saldo diário. Tem pico de 50 chamadas por segundo e tolera perda de até 5% (RNF2).

Se as duas responsabilidades dividirem processo e banco, uma falha ou um pico na consolidação afeta o registro de lançamentos.

## Decisão

Separar em dois serviços executáveis independentes: Lançamentos e Consolidado. Cada um tem seu próprio banco de dados. Nenhum serviço lê ou escreve no banco do outro.

## Alternativas descartadas

- Monólito modular com um banco único: mais simples de executar, mas a falha ou a carga da consolidação ainda compartilha processo e conexões com os lançamentos. Não atende RNF1 de forma evidente.
- Mais de dois serviços (por exemplo, um serviço de saldo separado da consolidação): divisão maior que o problema pede. Aumenta a operação sem ganho demonstrável para o escopo do desafio.
- Serviços separados com banco compartilhado: mantém o acoplamento no esquema de dados, que é o ponto mais difícil de evoluir.

## Ganho

- Falha ou lentidão na consolidação não impede o registro de lançamentos.
- Cada serviço escala e evolui sem depender do esquema do outro.
- Fronteira de responsabilidade fica explícita, o que atende ao requisito de desacoplamento.

## Consequências

- A consistência entre os dois serviços passa a ser eventual. O saldo consolidado pode ficar atrás do último lançamento por alguns instantes.
- Há dois processos para executar, o que exige Docker Compose ou um script de execução no README.
- A integração entre os serviços precisa de mensageria confiável. A decisão está na ADR 0003.
