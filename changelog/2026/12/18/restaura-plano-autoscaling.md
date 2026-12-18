# 2026-12-18 · restaura a seção de autoscaling como plano

Branch: `feat/fluxo-de-caixa`

## Alterado

- `README.md`: a seção "Evolução: autoscaling (plano, não medido)" voltou, idêntica à versão anterior ao commit `5d7630e`. O plano descreve KEDA na escrita, HPA na leitura e janela de estabilização no scale-down. Não descreve um autoscaler implementado.
- `README.md` e `docs/checklist.md`: a expressão "relato do coordenador" saiu dos documentos públicos e virou "relato de 18/12".

## Motivo

- O commit `5d7630e` retirou a seção inteira, mas a instrução do coordenador era só para não incluir o autoscaler implementado, que está na branch `feat/autoscaler`. O plano como texto é válido para a versão congelada.

## Verificado nesta rodada

- Comparação da seção restaurada com a versão de `5d7630e^`: idêntica.
- Busca por `feat/autoscaler`, `autoscaler`, termos de papel interno e `harness` em `README.md` e `docs/checklist.md`: nenhuma ocorrência.

## Não alterado

- Histórico: nenhum commit foi reescrito. A remoção de `5d7630e` continua no histórico, e esta restauração é um commit novo.
- `src/Painel`, que está no working tree de outra sessão e não entra aqui.
