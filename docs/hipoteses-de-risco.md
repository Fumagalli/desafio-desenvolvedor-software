# Hipóteses de risco

Registro de hipóteses de risco levantadas no projeto, com a verificação feita para cada uma. Cada entrada traz a hipótese, como foi verificada (comando ou `arquivo:linha`), o resultado e a condição em que a hipótese volta a ser risco.

Resultados possíveis: **descartada** (a verificação mostrou que não se aplica), **confirmada e corrigida** (existia, foi corrigida e a correção tem evidência) ou **aberta** (ainda não verificada).

Verificações feitas em 18/12, sobre o HEAD do repositório no momento da escrita.

---

## 1. XSS e injeção de HTML no painel

- **Hipótese:** uma mensagem ou campo exibido no painel poderia carregar HTML ou script malicioso, por exemplo um link para um site falso.
- **Como foi verificado:**
  - Mensagens de erro do domínio são texto fixo, sem eco da entrada do usuário. Em `src/Lancamentos.Domain/Lancamento.cs`, no HEAD, as linhas 31, 34, 37 e 42 lançam `DomainException` com texto literal. As únicas interpolações são o teto numérico de valor e o tamanho máximo da descrição, que são constantes do código, não entrada do usuário.
  - A descrição é texto livre, e o painel a exibe em `src/Painel/Pages/Home.razor:83`, com `<td>@lancamento.Descricao</td>`. A expressão de texto do Razor é codificada como HTML pelo framework. Esse comportamento é do Blazor e não foi testado neste projeto.
  - `grep -rn "MarkupString\|innerHTML" src/` retorna resultados, mas todos em `src/Painel/bin` e `src/Painel/obj`, que são artefatos gerados pelo build do runtime do Blazor (`dotnet.js`, `Microsoft.AspNetCore.Components.dll`, arquivos `.wasm`). Com `grep -rn "MarkupString\|innerHTML" src/ --exclude-dir=bin --exclude-dir=obj`, a busca não retorna nenhuma linha no código-fonte.
  - Política de conteúdo: `infra/nginx/seguranca.conf:4` envia `Content-Security-Policy-Report-Only`. Por ser report-only, ela não bloqueia nada ainda.
  - Recusa de caracteres de controle na descrição: não existe no HEAD. Não é citada como verificação até o commit correspondente existir.
- **Resultado:** descartada neste projeto. Não há `MarkupString` nem `innerHTML` no código da aplicação, e a descrição não é exibida como HTML.
- **Volta a ser risco se:**
  - alguém usar `MarkupString` ou `innerHTML` no painel;
  - a descrição sair por outro canal que interprete HTML, como e-mail em HTML, relatório exportado ou outro sistema que consuma o evento, sem escape;
  - a CSP continuar em report-only e alguém depender dela como proteção.
- **Nota:** o Stryker altera uma cópia temporária do código, só durante o teste de mutação. Ele não cria esse risco, porque a cópia não é publicada.

---

## 2. Forjar saldo pela fila do broker

- **Hipótese:** alguém na rede poderia publicar na fila do RabbitMQ com o usuário `guest`, com a senha padrão, e forjar lançamentos no saldo consolidado.
- **Como foi verificado:**
  - Antes da correção, o broker usava o usuário `guest` com a senha padrão, e as portas estavam abertas em todas as interfaces. Relato do coordenador do projeto: a publicação com `guest:guest` pela rede era aceita antes da correção. Esse relato não foi reproduzido pelo autor deste registro.
  - A correção está no commit `fe919ac`. Em `docker-compose.yml`, as portas do broker ficam em `127.0.0.1:5672` e `127.0.0.1:15672` (linhas 9 e 10), e o usuário e a senha vêm de `RABBITMQ_DEFAULT_USER` e `RABBITMQ_DEFAULT_PASS`, com valores padrão locais.
  - Relato da subida do zero feita pelo coordenador do projeto: `guest:guest` respondeu 401, e o novo usuário respondeu 200. Essa verificação não foi repetida pelo autor deste registro. O check `curl -u guest:guest localhost:15672/api/overview`, com resposta 401 esperada, fica para a próxima subida.
- **Resultado:** confirmada e corrigida (`fe919ac`).
- **Volta a ser risco se:**
  - o usuário `guest` voltar a ser o padrão do broker;
  - as portas do broker voltarem a ser publicadas em `0.0.0.0`;
  - a fila ficar acessível fora de `127.0.0.1` sem autenticação forte.
