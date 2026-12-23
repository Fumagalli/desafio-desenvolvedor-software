# Checklist de aceite

| ID | Requisito | Origem | Fonte | Status | Evidência |
| --- | --- | --- | --- | --- | --- |
| R1 | Nginx em 1.30 | explícita | "Nginx 1.30" | atendido | `docker-compose.yml:96` |
| R2 | Testes antes e depois | explícita | "com os testes rodados antes e depois" | atendido | `dotnet test tests/E2E` -> 3 passam na 1.29 e 3 na 1.30, com o Nginx no ar. Integração, que não usa o Nginx: 55 e 35 passam na 1.30; na 1.29, só o CI da branch principal, aprovado em 2026-12-21 |
| R3 | Rotas, bloqueios e cabeçalhos iguais | implícita | "Nginx 1.30" | atendido | `docs/aceite/nginx-1-30/medicao-nginx-1.29.8.txt` e `docs/aceite/nginx-1-30/medicao-nginx-1.30.9.txt`: rotas, 403 e 413 no painel e no gateway |
