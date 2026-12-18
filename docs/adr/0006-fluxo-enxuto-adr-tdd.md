# ADR 0006: Abordagem enxuta: ADR + TDD

Status: Aceita, revisável com dado novo. Aprovada pelo dono em 18/12 com a frase "vamos com o fluxo enxuto". Se surgir, no meio do caminho, dado que mostre que a escolha foi um erro, a abordagem muda.

## Contexto

O desafio tem prazo curto, com entrega no mesmo dia. Documento formal de produto e especificação antes do código não cabe nesse prazo, e os requisitos já estão fixados no enunciado.

## Decisão

- Os requisitos são rastreados em `docs/checklist.md`, com uma linha por item do enunciado.
- As decisões técnicas são registradas como ADRs em `docs/adr/`, no formato Contexto, Decisão, Alternativas descartadas, Ganho e Consequências.
- O código segue TDD: o teste de cada regra de negócio é escrito antes da implementação.
- Não há documento de produto nem especificação separados do enunciado e da checklist.

## Alternativas descartadas

- Documento de produto e especificação técnica formais antes do código: maior rastreabilidade formal, mas incompatível com o prazo.
- Código sem registro de decisão: não atende ao requisito de documentação do enunciado.

## Ganho

- Entrega no prazo com rastreabilidade de cada requisito e de cada decisão.
- Revisão objetiva: quem revisa compara a checklist com o código e as ADRs com as consequências.

## Consequências

- Sem documento de produto separado, o escopo fica definido pelo enunciado e pela checklist. Qualquer requisito novo entra primeiro na checklist.
- Evolução do escopo fica para depois da entrega, se houver tempo.
