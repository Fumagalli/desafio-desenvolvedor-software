# Verificação do painel no navegador

Script Playwright que abre o painel e confere o teto de valor (recusado sem enviar), o POST com `origem: "painel"`, a descrição com HTML exibida como texto, sem executar script, e, com `DIA_CHEIO`, a paginação: "Mostrando 1–50 de N", Anterior desabilitado na primeira página, Próxima levando a 51–100 e o auto-refresh mantendo a página.

Uso, com a stack no ar:

    cd tests/navegador
    npm install
    npx playwright install chromium
    PAINEL_URL=http://localhost:8080 npm run verificar

`DIA_CHEIO` é uma data com mais de 50 lançamentos (sem ela, a paginação não é verificada). `DIA_VAZIO` escolhe a data usada no lançamento de teste (padrão: dois dias atrás, dentro da janela). O resultado vai para `resultado/`. O script grava um lançamento de R$ 12,34 nessa data.

## Virada da meia-noite

`meia-noite.mjs` confere a virada do dia sem simular relógio. Ele escolhe o fuso horário em que a meia-noite real está mais próxima, abre o painel nesse fuso e espera a virada, o que leva até uma hora. Confere quatro pontos: a data padrão antes da virada, a troca sozinha depois dela, a data escolhida pelo usuário mantida e o formulário preenchido antes da virada enviando a mesma data que mostra. O script grava um lançamento de R$ 1,23.

    PAINEL_URL=http://localhost:8080 npm run meia-noite

Com `RELOGIO=simulado`, o Playwright adianta o relógio do navegador para 20 segundos antes da meia-noite de São Paulo, e a execução leva menos de um minuto. Serve para regressão rápida; a prova sem simulação é o modo padrão.
