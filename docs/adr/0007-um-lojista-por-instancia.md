# ADR 0007: Um lojista por instância como premissa

Status: Aceita, revisável com dado novo.

## Contexto

O enunciado descreve um único lojista que gerencia o próprio fluxo de caixa. Não pede isolamento entre lojistas nem consultas multi-lojista. Incluir um identificador de lojista em todas as tabelas, consultas e eventos aumentaria a complexidade do modelo sem atender a nenhum requisito do enunciado.

## Decisão

- Cada instância dos serviços atende um único lojista.
- O domínio de lançamento e a projeção de saldo não têm identificador de lojista.
- A separação entre lojistas, quando necessária, é feita por instância e banco próprios.

## Alternativas descartadas

- Coluna `LojistaId` em todas as tabelas e consultas, desde a primeira versão: adiciona complexidade e filtros em todo caminho de leitura e escrita, sem requisito que os justifique.
- Multi-tenancy com esquema compartilhado e filtro global no Entity Framework: mais difícil de testar e de auditar do que a separação por instância, e fora do escopo do enunciado.

## Ganho

- Modelo mais simples, com menos campos e menos chaves compostas.
- Consultas de saldo são buscas diretas por data.

## Consequências

- Atender mais de um lojista exige evolução do modelo: inclusão de `LojistaId` em lançamentos, projeção e chaves. Isso entra como melhoria futura no README.
- O enunciado é atendido, mas a premissa precisa ser explícita para quem for avaliar a solução.
