# Checklist de requisitos do desafio

Fonte: [enunciado.md](enunciado.md). Uma linha por requisito, com a citação literal do enunciado.

Legenda de status: `pendente` (nada implementado ainda), `em andamento` (decisão ou documentação existe, código ou evidência não), `atendido` (evidência verificada).

Os itens sem evidência ficam como `pendente` até haver arquivo, teste ou comando que os comprove.

## Papel do Desenvolvedor de Software

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "converter as necessidades do negócio em um código operacional, claro e simples de manter" | Domínio de lançamentos e de consolidação separados em camadas, com nomes alinhados ao vocabulário do negócio (crédito, débito, saldo diário) | pendente | pendente |
| "Conhecer profundamente estruturas de dados, orientação a objetos e boas práticas de codificação" | Modelagem do agregado de lançamento, com validações no método fábrica Registrar e exceção de domínio (DomainException); decisões registradas nas ADRs | docs/adr/0002-dois-servicos-banco-por-servico.md, docs/adr/0004-consolidado-projecao-e-cache.md | em andamento |
| "Espera-se a aplicação prática de padrões de projeto (Design Patterns), princípios SOLID e Clean Code" | Injeção de dependência por interface nas camadas de aplicação e infraestrutura; Transactional Outbox como padrão de integração | docs/adr/0003-rabbitmq-masstransit-outbox.md | em andamento |
| "A qualidade do produto deve ser assegurada por meio da elaboração e atualização constante de testes automatizados, sejam eles de integração ou unitários" | Fluxo TDD: testes escritos antes da implementação, unitários no domínio e de integração na infraestrutura | docs/adr/0006-fluxo-enxuto-adr-tdd.md (fluxo); suíte de testes pendente | pendente |
| "atenção especial à performance do sistema, ao manejo adequado de erros e à divisão coerente de responsabilidades" | Leitura do consolidado por projeção pré-calculada e cache; exceção de domínio traduzida em ProblemDetails 400; serviços separados por responsabilidade | docs/adr/0002-dois-servicos-banco-por-servico.md, docs/adr/0004-consolidado-projecao-e-cache.md | em andamento |

## Objetivo do Desafio

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "Criar um sistema funcional e com boa arquitetura interna que satisfaça as necessidades de negócio solicitadas" | Dois serviços (lançamentos e consolidado) com banco próprio e comunicação assíncrona | docs/adr/0002-dois-servicos-banco-por-servico.md, docs/adr/0003-rabbitmq-masstransit-outbox.md | em andamento |
| "medir sua aptidão na resolução de problemas lógicos e na escrita de um código organizado, limpo e preparado para testes" | Código organizado por camadas com testes desde o início (fluxo da ADR 0006) | pendente | pendente |
| "Qualidade do Código: Uso efetivo das regras de Clean Code e princípios SOLID" | Revisão de código contra SOLID e Clean Code antes de cada entrega (Revisor-Desafio) | pendente | pendente |
| "Testabilidade: Criação de rotinas de testes automatizados para atestar o funcionamento correto das lógicas de negócio" | Testes unitários para regras de saldo e lançamento; testes de integração para o fluxo de outbox | pendente | pendente |
| "Desacoplamento: Isolamento evidente das atribuições em diferentes camadas da aplicação (como infraestrutura, aplicação e domínio)" | Camadas domínio, aplicação e infraestrutura em projetos separados, com dependência apontando para o domínio | pendente | pendente |
| "Documentação: Explicações transparentes sobre as escolhas técnicas realizadas e sobre como executar a aplicação" | ADRs para cada decisão técnica relevante; README com instruções de execução | docs/adr/; README pendente | em andamento |

## Descritivo da Solução

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "gerenciar o fluxo de caixa do dia a dia, registrando créditos e débitos" | Endpoint de registro de lançamento do tipo crédito ou débito, persistido no serviço de lançamentos | pendente | pendente |
| "demandar um relatório que apresente o saldo consolidado diariamente" | Serviço de consolidado monta a projeção diária de saldo e a expõe por consulta com cache | docs/adr/0004-consolidado-projecao-e-cache.md | em andamento |

## Requisitos de Negócio

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "Uma aplicação focada na gestão dos lançamentos financeiros" | Serviço de lançamentos com API própria e banco próprio | docs/adr/0002-dois-servicos-banco-por-servico.md | em andamento |
| "Uma aplicação responsável por fornecer o saldo diário consolidado" | Serviço de consolidado com projeção diária e leitura pelo cache | docs/adr/0004-consolidado-projecao-e-cache.md | em andamento |

## Requisitos Técnicos Obrigatórios

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "O projeto precisa ser construído utilizando a linguagem C#" | Solução em C# sobre .NET 10 | docs/adr/0001-dotnet-10.md | em andamento |
| "Criação de rotinas de Testes" | Projetos de teste unitário e de integração na solução | pendente | pendente |
| "Utilização de Boas práticas de engenharia de software (como Clean Code, SOLID e Design Patterns)" | Mesmo tratamento dos requisitos de Papel e Objetivo acima | pendente | pendente |
| "Arquivo Readme contendo os passos detalhados para rodar a aplicação localmente, seus pré-requisitos e seu modo de funcionamento" | README na raiz com pré-requisitos, passos de execução e descrição do funcionamento | README.md pendente | pendente |
| "Disponibilizar o código-fonte em um repositório público no GitHub" | Publicação do repositório no GitHub ao final da entrega | pendente (repositório sem remoto configurado) | pendente |

## Requisitos Opcionais

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "Desenho da Solução: Adição de representações visuais ou diagramas detalhando a arquitetura adotada" | Diagrama de componentes e de fluxo de consolidação no README ou em docs/ | pendente | pendente |
| "Uso de processamento assíncrono, filas ou mensageria na integração dos serviços" | RabbitMQ com MassTransit entre lançamentos e consolidado | docs/adr/0003-rabbitmq-masstransit-outbox.md | em andamento |
| "Uso de containers para empacotar a aplicação (como o Docker)" | Docker Compose com serviços da aplicação, RabbitMQ e PostgreSQL | pendente | pendente |

## Requisitos Não Funcionais

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "A aplicação de gestão de lançamentos precisa continuar operante mesmo em caso de falha no sistema de consolidação diária" | Lançamentos grava no próprio banco e publica evento pelo outbox, sem chamar o consolidado de forma síncrona | docs/adr/0003-rabbitmq-masstransit-outbox.md | em andamento |
| "o sistema de consolidação chega a processar 50 chamadas por segundo, tolerando uma perda máxima de 5% dessas requisições" | Interpretação adotada: os 5% de tolerância valem só para requisições HTTP de leitura do saldo a 50 req/s, medidas com k6 (limiar http_req_failed < 0.05). Eventos de ingestão têm perda zero, com fila, retry e DLQ. Leitura por projeção pré-calculada, OutputCache de 5 s e limitador de 200 req/s com fila; 429 contado como perda acima da capacidade. Ingestão com upsert atômico e idempotência por ON CONFLICT (ADR 0008) | docs/adr/0004-consolidado-projecao-e-cache.md; docs/adr/0008-idempotencia-do-consumidor.md; teste de carga pendente (k6) | em andamento |

## Observações

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "considere todos os requisitos técnicos listados, porém sem se limitar estritamente a eles" | Esta checklist cobre todos os itens do enunciado, inclusive os opcionais | docs/checklist.md | em andamento |
| "evidenciar sua capacidade de organização de código e seu discernimento nas tomadas de decisão" | ADRs com alternativas descartadas e consequências de cada decisão | docs/adr/ | em andamento |
| "relatar no Readme possíveis melhorias futuras no sistema ou funcionalidades que você desejaria ter construído" | Seção de evoluções no README com base nas consequências das ADRs | README pendente | pendente |
