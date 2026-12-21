# Checklist de requisitos do desafio

Fonte: [enunciado.md](enunciado.md). Uma linha por requisito, com a citação literal do enunciado.

Legenda de status: `pendente` (nada implementado ainda), `em andamento` (implementado, mas com parte não verificada ou não medida), `atendido` (evidência verificada).

Evidências de execução ponta a ponta foram medidas em 18/12 às 11h15, salvo indicação contrária. Os detalhes estão no [README](../README.md), na seção Estado da entrega.

## Papel do Desenvolvedor de Software

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "converter as necessidades do negócio em um código operacional, claro e simples de manter" | Registro de lançamento e saldo diário funcionando ponta a ponta, com nomes do domínio (crédito, débito, saldo diário) | README, seção Endpoints; execução de 18/12 (POST 201, saldo 149,75) | atendido |
| "Conhecer profundamente estruturas de dados, orientação a objetos e boas práticas de codificação" | Agregado de lançamento com validações no método fábrica `Registrar` e exceção de domínio (`DomainException`); decisões registradas nas ADRs | src/Lancamentos.Domain/Lancamento.cs; docs/adr/ | atendido |
| "Espera-se a aplicação prática de padrões de projeto (Design Patterns), princípios SOLID e Clean Code" | Repositório exposto por interface (`ILancamentoRepository`) e registrado por injeção de dependência; Transactional Outbox; projeção pré-calculada com cache | src/Lancamentos.Application/Abstracoes.cs; src/Lancamentos.Infrastructure/DependencyInjection.cs; docs/adr/0003, docs/adr/0004 | atendido |
| "A qualidade do produto deve ser assegurada por meio da elaboração e atualização constante de testes automatizados, sejam eles de integração ou unitários" | Testes unitários e de integração dos dois serviços aprovados sem falhas em `dotnet test` | tests/Lancamentos.Domain.Tests, tests/Lancamentos.Application.Tests, tests/Consolidado.Tests, tests/Consolidado.IntegrationTests, tests/Lancamentos.IntegrationTests | atendido |
| "atenção especial à performance do sistema, ao manejo adequado de erros e à divisão coerente de responsabilidades" | Leitura por projeção com OutputCache; erro de domínio traduzido em ProblemDetails 400; p95 de 1,17 ms na leitura medida | README, seção RNF2; execução de 18/12 (valor negativo, 400) | atendido |

## Objetivo do Desafio

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "Criar um sistema funcional e com boa arquitetura interna que satisfaça as necessidades de negócio solicitadas" | Dois serviços com banco próprio, comunicação por fila, e o fluxo ponta a ponta executado | README, seções Estado da entrega e Arquitetura; execução de 18/12 | atendido |
| "medir sua aptidão na resolução de problemas lógicos e na escrita de um código organizado, limpo e preparado para testes" | Código em camadas (Domain, Application, Infrastructure, Api) em cada serviço, com testes unitários e de integração aprovados | src/; tests/; `dotnet test` | atendido |
| "Qualidade do Código: Uso efetivo das regras de Clean Code e princípios SOLID" | Dependências apontam para o domínio: Domain não referencia outro projeto; Application referencia Domain; Infrastructure referencia Application; Api referencia Infrastructure. Repositório exposto por interface e registrado por DI | src/*/*.csproj (ProjectReference); src/Lancamentos.Application/Abstracoes.cs; src/Lancamentos.Infrastructure/DependencyInjection.cs | atendido |
| "Testabilidade: Criação de rotinas de testes automatizados para atestar o funcionamento correto das lógicas de negócio" | Testes unitários das regras de lançamento e de saldo; testes de integração da consolidação idempotente e da publicação de eventos. Todos aprovados | `dotnet test` (18/12); tests/*IntegrationTests | atendido |
| "Desacoplamento: Isolamento evidente das atribuições em diferentes camadas da aplicação (como infraestrutura, aplicação e domínio)" | Projetos separados para Domain, Application, Infrastructure e Api em cada serviço, com referências no sentido do domínio | src/Lancamentos.*, src/Consolidado.*, referências em `*.csproj` | atendido |
| "Documentação: Explicações transparentes sobre as escolhas técnicas realizadas e sobre como executar a aplicação" | ADRs 0001 a 0010 e README com comandos, portas e exemplos executados; Swagger UI nas duas APIs | docs/adr/; README.md, seção Documentação da API; Swagger em `/swagger` (commit `08bfabf`) | atendido |

## Descritivo da Solução

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "gerenciar o fluxo de caixa do dia a dia, registrando créditos e débitos" | `POST /lancamentos` registra crédito e débito, persistidos no serviço de Lançamentos | execução de 18/12 (POST crédito e débito, 201) | atendido |
| "demandar um relatório que apresente o saldo consolidado diariamente" | `GET /saldos/{data}` devolve saldo do dia, com zero para dia sem movimento | execução de 18/12 (saldo 149,75; dia sem lançamento, 200) | atendido |

## Requisitos de Negócio

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "Uma aplicação focada na gestão dos lançamentos financeiros" | Serviço de Lançamentos com API e banco próprios | src/Lancamentos.Api; docs/adr/0002 | atendido |
| "Uma aplicação responsável por fornecer o saldo diário consolidado" | Serviço de Consolidado com projeção diária e leitura por OutputCache | src/Consolidado.Api; execução de 18/12 | atendido |

## Requisitos Técnicos Obrigatórios

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "O projeto precisa ser construído utilizando a linguagem C#" | Solução em C# sobre .NET 10.0.405, fixado em `global.json` | global.json; `dotnet test` (18/12) | atendido |
| "Criação de rotinas de Testes" | Testes unitários e de integração dos dois serviços aprovados | `dotnet test` (18/12); tests/ | atendido |
| "Utilização de Boas práticas de engenharia de software (como Clean Code, SOLID e Design Patterns)" | Mesmo tratamento dos requisitos de Papel e Objetivo acima | docs/adr/; src/ | atendido |
| "Arquivo Readme contendo os passos detalhados para rodar a aplicação localmente, seus pré-requisitos e seu modo de funcionamento" | README com pré-requisitos, comandos executados, portas, exemplos e descrição do funcionamento | README.md, seção Verificação em ambiente limpo (18/12, 12h31) | atendido |
| "Disponibilizar o código-fonte em um repositório público no GitHub" | Repositório em https://github.com/Fumagalli/desafio-desenvolvedor-software, público desde 21/12 | `git -c credential.helper= ls-remote https://github.com/Fumagalli/desafio-desenvolvedor-software.git` -> respondeu sem credencial em 21/12, com a main em cf63f4b | atendido |

## Requisitos Opcionais

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "Desenho da Solução: Adição de representações visuais ou diagramas detalhando a arquitetura adotada" | Diagrama C4 de contêineres e diagrama de fluxo de lançamento no README | README.md, seção Arquitetura | atendido |
| "Uso de processamento assíncrono, filas ou mensageria na integração dos serviços" | RabbitMQ com MassTransit e outbox entre Lançamentos e Consolidado | docker-compose.yml; docs/adr/0003; execução de RNF1 em 18/12 | atendido |
| "Uso de containers para empacotar a aplicação (como o Docker)" | Docker Compose com os dois serviços, RabbitMQ, PostgreSQL e k6 em perfil de carga | docker-compose.yml; `docker compose config` válido; stack subida em 18/12; build sem cache em 57 s, sem erros, em máquina limpa | atendido |

## Requisitos Não Funcionais

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "A aplicação de gestão de lançamentos precisa continuar operante mesmo em caso de falha no sistema de consolidação diária" | Lançamentos grava no próprio banco e publica pelo outbox, sem chamada síncrona ao Consolidado. A fila é declarada pelo publicador, e os eventos ficam retidos sem o Consolidado | execução de 18/12 (POST 201 com Consolidado parado; saldo convergiu ao subir); docs/adr/0003; teste Evento_fica_retido_na_fila_mesmo_sem_consolidado | atendido |
| "o sistema de consolidação chega a processar 50 chamadas por segundo, tolerando uma perda máxima de 5% dessas requisições" | Leitura a 50 req/s em três cenários, todos com 0,00% de falha: uma data com cache (p95 de 1,17 ms), datas variadas consultando o banco (p95 de 3,61 ms) e queda de uma instância com duas réplicas atrás de nginx (p95 de 4,16 ms). Com uma instância, a mesma queda deu 23,58% de falha. OutputCache de 5 s e limitador de 200 req/s. Ingestão acima de 50/s, com 100 caixas e 60 s: 65 lançamentos por segundo, 4.027 lançamentos, 0 falhas no POST, p95 de 13,48 ms e saldo fechado ao centavo 0 s após a carga (commit `0c58088`). Escada de lojas, até 200 lançamentos/s no último patamar: 26.799 POSTs com check 201 em 100% e 0 falhas, sem conferência de saldo. A meta de 50 por segundo do enunciado é do sistema de consolidação; a ingestão e o consumo acompanharam acima dela | `tests/carga/resultado/resumo.json`; `tests/carga/resultado/resumo-datas-variadas.json`; `tests/carga/resultado/resumo-queda-1-instancia.json`; `tests/carga/resultado/resumo-queda-2-replicas.json`; `tests/carga/resultado/lojas-escada-200.json`; `tests/carga/resultado/caixas-ingestao-acima-50.json` (commit `0c58088`); README, seções RNF2 e Autoscaling; docs/adr/0004 | atendido |

## Entregas adicionais

Itens que não estão no enunciado. Ficam aqui para rastrear o que foi feito além do pedido.

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| Entrega adicional: painel de saldo | Painel Blazor WebAssembly em `:8080`, com saldo do dia, lançamentos e formulário de registro | src/Painel; commits `4b488a0`, `8f731db` e `173cec6`; porta `8080` respondeu 200 com o build de `173cec6`; README, seção Painel | atendido |
| Entrega adicional: observabilidade | OpenTelemetry nas duas APIs, com Jaeger em `:16686`. Um POST gerou um trace com 9 spans entre as duas APIs | commit `80aaed3` e `ee64017`; Jaeger respondeu 200; trace versionado em `tests/observabilidade/trace-post-lancamento.json` (traceID `3aeebb3399a14ea0254b4a732950d077`, 9 spans), commit `e81bf61`; README, seção Observabilidade | atendido |
| Entrega adicional: reprocessamento da fila de erro | `POST /admin/dlq/reprocessar`, com cabeçalho `X-Api-Key`, devolve mensagens para a fila principal, e o saldo as consolida uma única vez. Teste derruba a tabela de saldo, força a falha, reprocessa, confere saldo 10,00 e que o reenvio não soma | tests/Consolidado.IntegrationTests/ReprocessamentoConsolidaSaldoTests.cs (commit `b841df9`); tests/Consolidado.IntegrationTests/ReprocessamentoFilaDeErroTests.cs (commit `80aaed3`); README, seção Reprocessamento | atendido |
| Entrega adicional: reenvio do cliente não duplica lançamento | `POST /lancamentos` aceita `Idempotency-Key`: mesma chave e mesmo corpo devolvem o mesmo lançamento, sem duplicar; corpo diferente responde 422; chave longa responde 400 | tests/Lancamentos.IntegrationTests/IdempotenciaTests.cs (commit `acc094c`); E2E da suíte no commit `967003a`; roteiro executado na verificação em máquina do zero de 18/12, commit `967003a`, com a1: 201, reenvio: 201, corpo diferente: 422 | atendido |
| Entrega adicional: divergência entre saldo e lançamentos é detectável | `GET /admin/reconciliacao/{data}`, com X-Api-Key, compara o saldo consolidado com `GET /lancamentos/totais` e responde `ok` ou `divergente`, com os totais dos dois lados. Responde 502 se o Lançamentos não responder | tests/Consolidado.IntegrationTests/ReconciliacaoTests.cs (commit `a9a1447`); E2E da suíte no commit `967003a`; reconciliação executada na verificação em máquina do zero de 18/12, commit `967003a`: situacao ok com 200.00, 50.25 e 149.75 | atendido |
| Entrega adicional: duas réplicas do Consolidado atrás de nginx | `consolidado-api` com duas réplicas e gateway nginx em `:8082`. Queda de uma instância: 23,58% com uma instância e 0,00% com duas réplicas | commit `ee64017`; `tests/carga/queda.sh`; `tests/carga/resultado/resumo-queda-1-instancia.json` e `resumo-queda-2-replicas.json`; README, seção RNF2 | atendido |
| Entrega adicional: correção de lançamento por estorno | `POST /lancamentos/{id}/estorno` cria o lançamento inverso, na data do original e ligado a ele. Um estorno por lançamento, garantido por índice único; a repetição devolve o mesmo | tests/Lancamentos.Domain.Tests/EstornoTests.cs; tests/Lancamentos.IntegrationTests/EstornoTests.cs e EstornoConcorrenteTests.cs; tests/E2E/FluxoDeCaixaTests.cs; execução de 21/12 na stack: 201, repetição 200, estorno de estorno 422, inexistente 404, saldo de 320,00 menos 150,00 em 170,00 e reconciliação ok; docs/adr/0010 | atendido |

## Observações

| requisito | como atendemos | evidência | status |
| --- | --- | --- | --- |
| "considere todos os requisitos técnicos listados, porém sem se limitar estritamente a eles" | Esta checklist cobre todos os itens do enunciado, inclusive os opcionais | docs/checklist.md | atendido |
| "evidenciar sua capacidade de organização de código e seu discernimento nas tomadas de decisão" | ADRs com alternativas descartadas e consequências de cada decisão | docs/adr/ | atendido |
| "relatar no Readme possíveis melhorias futuras no sistema ou funcionalidades que você desejaria ter construído" | Seção de melhorias futuras no README, com as medições pendentes | README.md, seção Melhorias futuras | atendido |
