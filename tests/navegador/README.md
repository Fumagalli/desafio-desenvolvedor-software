# Verificação do painel no navegador

Script Playwright que abre o painel e confere o teto de valor (recusado sem enviar), o POST com `origem: "painel"`, a descrição com HTML exibida como texto, sem executar script, e, com `DIA_CHEIO`, a paginação: "Mostrando 1–50 de N", Anterior desabilitado na primeira página, Próxima levando a 51–100 e o auto-refresh mantendo a página.

Uso, com a stack no ar:

    cd tests/navegador
    npm install
    npx playwright install chromium
    PAINEL_URL=http://localhost:8080 npm run verificar

`DIA_CHEIO` é uma data com mais de 50 lançamentos (sem ela, a paginação não é verificada). `DIA_VAZIO` escolhe a data usada no lançamento de teste (padrão: dois dias atrás, dentro da janela). O resultado vai para `resultado/`. O script grava um lançamento de R$ 12,34 nessa data.

A virada da meia-noite não é coberta aqui: o relógio simulado do Playwright não afeta o relógio do .NET no WebAssembly. Ela é coberta pelos testes unitários do painel.
