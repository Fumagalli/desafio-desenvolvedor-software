# Verificação do painel no navegador

Script Playwright que abre o painel e confere três comportamentos: o teto de valor é recusado sem enviar, o POST leva `origem: "painel"` e uma descrição com HTML aparece como texto, sem executar script.

Uso, com a stack no ar:

    cd tests/navegador
    npm install
    npx playwright install chromium
    PAINEL_URL=http://localhost:8080 npm run verificar

`DIA_VAZIO` escolhe a data usada no lançamento de teste (padrão: dois dias atrás, dentro da janela). O resultado vai para `resultado/`. O script grava um lançamento de R$ 12,34 nessa data.

A virada da meia-noite não é coberta aqui: o relógio simulado do Playwright não afeta o relógio do .NET no WebAssembly. Ela é coberta pelos testes unitários do painel.
