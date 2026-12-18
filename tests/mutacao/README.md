# Teste de mutação dos domínios

Stryker.NET 5.2.0, execução única em 2026-12-18, fora do CI. Nada foi corrigido a partir deste resultado.

```bash
dotnet tool restore
cd tests/Lancamentos.Domain.Tests && dotnet dotnet-stryker --project Lancamentos.Domain.csproj -r json -O ../../.stryker/Lancamentos
cd ../Consolidado.Tests && dotnet dotnet-stryker --project Consolidado.Domain.csproj -r json -O ../../.stryker/Consolidado
```

| Projeto | Score | Mortos | Sobreviventes | Ignorados pelo Stryker | Relatório |
| --- | --- | --- | --- | --- | --- |
| Lancamentos.Domain | 86,11% | 31 | 5 | 1 | [lancamentos-domain.json](lancamentos-domain.json) |
| Consolidado.Domain | 75,00% | 6 | 2 | 1 | [consolidado-domain.json](consolidado-domain.json) |

As contagens vêm do JSON. O HTML não foi versionado; acrescente `-r html` para gerá-lo.

A propriedade do saldo em `Consolidado.IntegrationTests` não entra no score: ela exercita o SQL do repositório, não o domínio.

## Sobreviventes

| Onde | Mutação | Leitura |
| --- | --- | --- |
| `Lancamento.cs:31` | mensagem de tipo inválido vira `""` | os testes conferem só o `Campo`, não a mensagem |
| `Lancamento.cs:34` | mensagem de valor inválido vira `""` | idem; é a mensagem que informa o teto e as casas decimais |
| `Lancamento.cs:37` | mensagem de data obrigatória vira `""` | idem |
| `Lancamento.cs:42` | mensagem de descrição longa vira `""` | idem |
| `Lancamento.cs:44` | `valor + 0.00m` vira `valor - 0.00m` | mutante equivalente: valor e escala do `decimal` são os mesmos |
| `Movimento.cs:22` | mensagem de valor não positivo vira `""` | os testes conferem só o tipo da exceção |
| `Movimento.cs:28` | mensagem de tipo desconhecido vira `""` | idem |

Nenhum sobrevivente altera regra de cálculo ou de validação. O que falta é afirmar o texto das mensagens, caso ele seja considerado contrato.
