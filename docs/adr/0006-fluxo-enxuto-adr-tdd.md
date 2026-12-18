# ADR 0006: Fluxo enxuto com ADR e TDD, sem PRD

Status: Aceita para este desafio, revisável com dado novo. Esta decisão é uma exceção declarada ao fluxo padrão e depende de aprovação do dono do repositório (ver Consequências).

## Contexto

O desafio tem prazo curto, com entrega no mesmo dia. O fluxo padrão do workspace (`RULES.md`, Seções 2 e 3) exige PRD e SPEC aprovados antes de código de aplicação classificado como STANDARD. Esse fluxo é pesado para um escopo com requisitos já fixados no enunciado.

## Decisão

- Os requisitos são rastreados em `docs/checklist.md`, com uma linha por item do enunciado.
- As decisões técnicas são registradas como ADRs em `docs/adr/`, no formato Contexto, Decisão, Alternativas descartadas, Ganho e Consequências.
- O código segue TDD: o teste de cada regra de negócio é escrito antes da implementação.
- Não há PRD nem SPEC separados para este desafio.

## Alternativas descartadas

- Fluxo completo com PRD, SPEC, tests.md e revisão humana antes do código: cumpre a regra padrão, mas não cabe no prazo de um dia.
- Código sem documentação de decisão: contraria o requisito de documentação do enunciado e a regra de evidência das decisões.

## Ganho

- Entrega no prazo com rastreabilidade de cada requisito e de cada decisão.
- Revisão objetiva: o revisor compara a checklist com o código e as ADRs com as consequências.

## Consequências

- Exceção à Seção 2 de `RULES.md` (PRD obrigatório para STANDARD). Precisa de aprovação explícita do dono antes da entrega, ou de classificação formal como exceção registrada.
- Sem PRD, o escopo fica definido apenas pelo enunciado e pela checklist. Qualquer requisito novo entra primeiro na checklist.
- Revisável: se o prazo ou a regra mudar, o fluxo volta ao padrão para o próximo ciclo.
