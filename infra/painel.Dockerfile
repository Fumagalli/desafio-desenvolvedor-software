FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props FluxoCaixa.slnx ./
COPY src/ src/
RUN dotnet publish src/Painel/Painel.csproj -c Release -o /app

FROM nginx:1.30-alpine
COPY infra/nginx/painel.conf /etc/nginx/conf.d/default.conf
COPY infra/nginx/seguranca.conf /etc/nginx/seguranca.conf
COPY --from=build /app/wwwroot /usr/share/nginx/html
EXPOSE 8080
