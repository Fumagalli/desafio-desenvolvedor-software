# 2026-12-18 · documentação alinhada à fila declarada pelo publicador

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`: limitação de eventos antes da primeira subida removida, da seção de estado, da arquitetura, do roteiro de RNF1, de RNF2 e das melhorias futuras. Nota de Docker para os testes de integração. Comando único de testes, `dotnet test FluxoCaixa.slnx`.
- `docs/adr/0004-consolidado-projecao-e-cache.md`: a fila é declarada pelo publicador, e a perda zero não depende da ordem de subida. Teste de integração citado.
- `docs/checklist.md`: linhas de RNF1 e RNF2 e de melhorias futuras atualizadas para o mesmo estado.

## Verificado nesta rodada

- Commit `a91d949`: o publicador declara a fila com `DeployPublishTopology` e `BindQueue` em `Lançamentos.Infrastructure/DependencyInjection.cs`.
- `dotnet test tests/Lancamentos.IntegrationTests/Lancamentos.IntegrationTests.csproj`: teste `Evento_fica_retido_na_fila_mesmo_sem_consolidado` aprovado.

## Não alterado

- Código em `src/` e `tests/`.
- Resultados de carga em `tests/carga/`, que pertencem ao coordenador.
