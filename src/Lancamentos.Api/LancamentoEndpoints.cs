using FluxoCaixa.Contracts;
using System.Globalization;
using System.Text.Json.Nodes;
using Lancamentos.Application;
using Lancamentos.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;

namespace Lancamentos.Api;

public sealed record RegistrarLancamentoRequest(TipoLancamento Tipo, decimal Valor, DateOnly Data, string? Descricao, string? Origem = null);

public sealed record LancamentoResponse(Guid Id, TipoLancamento Tipo, decimal Valor, DateOnly Data, string? Descricao, DateTimeOffset CriadoEm, string? Origem, Guid? EstornoDe)
{
    public static LancamentoResponse De(Lancamento lancamento) => new(
        lancamento.Id, lancamento.Tipo, lancamento.Valor, lancamento.Data, lancamento.Descricao, lancamento.CriadoEm, lancamento.Origem, lancamento.EstornoDe);
}

internal static class LancamentoEndpoints
{
    public const string PoliticaDeRegistro = "registro";
    private const int TamanhoMaximoPagina = 200;
    private const string CabecalhoTotal = "X-Total-Count";

    public static void MapLancamentos(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/lancamentos");

        grupo.MapPost("/", async (
            RegistrarLancamentoRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? chave,
            RegistrarLancamentoHandler handler,
            CancellationToken cancellationToken) =>
        {
            var comando = new RegistrarLancamentoCommand(request.Tipo, request.Valor, request.Data, request.Descricao, chave, request.Origem);
            var lancamento = await handler.ExecutarAsync(comando, cancellationToken);
            return Results.Created($"/lancamentos/{lancamento.Id}", LancamentoResponse.De(lancamento));
        })
            .WithSummary("Registra um crédito ou débito")
            .WithDescription("Tipo Credito ou Debito, valor positivo com até 2 casas, data yyyy-MM-dd e descrição opcional de até 200 caracteres. A data vai de 365 dias atrás até 1 dia à frente (UTC). Origem é opcional e identifica o canal, não o autor: até 50 caracteres entre letras minúsculas sem acento, dígitos e hífen. Com o cabeçalho Idempotency-Key, repetir o mesmo corpo devolve o mesmo lançamento; corpo diferente devolve 422.")
            .Produces<LancamentoResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(PoliticaDeRegistro)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .AddOpenApiOperationTransformer((operation, _, _) =>
            {
                if (operation.RequestBody?.Content?.TryGetValue("application/json", out var conteudo) is true)
                {
                    conteudo.Example = new JsonObject
                    {
                        ["tipo"] = "Credito",
                        ["valor"] = 150.75m,
                        ["data"] = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        ["descricao"] = "Venda no balcão",
                        ["origem"] = "caixa"
                    };
                }

                if (operation.Responses?["201"] is OpenApiResponse criado)
                {
                    criado.Headers = new Dictionary<string, IOpenApiHeader>
                    {
                        ["Location"] = new OpenApiHeader
                        {
                            Description = "Endereço do lançamento criado",
                            Schema = new OpenApiSchema { Type = JsonSchemaType.String }
                        }
                    };
                }

                return Task.CompletedTask;
            });

        grupo.MapPost("/{id:guid}/estorno", async (Guid id, EstornarLancamentoHandler handler, CancellationToken cancellationToken) =>
        {
            var resultado = await handler.ExecutarAsync(id, cancellationToken);
            var corpo = LancamentoResponse.De(resultado.Estorno);
            return resultado.Criado
                ? Results.Created($"/lancamentos/{resultado.Estorno.Id}", corpo)
                : Results.Ok(corpo);
        })
            .WithSummary("Estorna um lançamento")
            .WithDescription("Sem corpo. Cria um lançamento de tipo oposto, com o mesmo valor e a mesma data do original, que permanece inalterado. A janela de 365 dias não se aplica. Cada lançamento é estornado uma só vez: a repetição devolve 200 com o mesmo estorno, sem novo evento. Estornar um estorno devolve 422.")
            .Produces<LancamentoResponse>(StatusCodes.Status201Created)
            .Produces<LancamentoResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(PoliticaDeRegistro);

        grupo.MapGet("/totais", async (DateOnly data, ILancamentoRepository repositorio, CancellationToken cancellationToken) =>
            Results.Ok(await repositorio.TotalizarAsync(data, cancellationToken)))
            .WithSummary("Soma os créditos e débitos de uma data")
            .Produces<TotaisDoDia>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        grupo.MapGet("/{id:guid}", async (Guid id, ILancamentoRepository repositorio, CancellationToken cancellationToken) =>
            await repositorio.ObterPorIdAsync(id, cancellationToken) is { } lancamento
                ? Results.Ok(LancamentoResponse.De(lancamento))
                : Results.NotFound())
            .WithSummary("Obtém um lançamento pelo id")
            .Produces<LancamentoResponse>()
            .Produces(StatusCodes.Status404NotFound);

        grupo.MapGet("/", async (DateOnly data, HttpResponse resposta, ILancamentoRepository repositorio, CancellationToken cancellationToken, int pagina = 1, int tamanho = 50) =>
        {
            if (pagina < 1)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["pagina"] = ["Página começa em 1."] });

            if (tamanho is < 1 or > TamanhoMaximoPagina)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["tamanho"] = [$"Tamanho deve estar entre 1 e {TamanhoMaximoPagina}."] });

            var total = await repositorio.ContarPorDataAsync(data, cancellationToken);
            var lancamentos = await repositorio.ListarPorDataAsync(data, pagina, tamanho, cancellationToken);
            DescreverPaginacao(resposta, data, pagina, tamanho, total);
            return Results.Ok(lancamentos.Select(LancamentoResponse.De));
        })
            .WithSummary("Lista os lançamentos de uma data")
            .WithDescription("Paginado: pagina começa em 1 e tamanho vai de 1 a 200; fora disso, 400. Exemplo: ?data=2026-12-18&pagina=1&tamanho=50.")
            .Produces<IEnumerable<LancamentoResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .AddOpenApiOperationTransformer((operation, _, _) =>
            {
                if (operation.Responses?["200"] is OpenApiResponse sucesso)
                {
                    sucesso.Headers = new Dictionary<string, IOpenApiHeader>
                    {
                        [CabecalhoTotal] = new OpenApiHeader
                        {
                            Description = "Quantidade de lançamentos da data, somadas todas as páginas",
                            Schema = new OpenApiSchema { Type = JsonSchemaType.Integer }
                        },
                        ["Link"] = new OpenApiHeader
                        {
                            Description = "Páginas vizinhas, rel=\"next\" e rel=\"prev\", como referência relativa (RFC 8288); ausente quando há uma só",
                            Schema = new OpenApiSchema { Type = JsonSchemaType.String }
                        }
                    };
                }

                return Task.CompletedTask;
            });
    }

    private static void DescreverPaginacao(HttpResponse resposta, DateOnly data, int pagina, int tamanho, int total)
    {
        string Ligacao(int alvo, string relacao) =>
            string.Create(CultureInfo.InvariantCulture, $"<?data={data:yyyy-MM-dd}&pagina={alvo}&tamanho={tamanho}>; rel=\"{relacao}\"");

        var ligacoes = new List<string>();

        if ((long)pagina * tamanho < total)
            ligacoes.Add(Ligacao(pagina + 1, "next"));

        if (pagina > 1)
            ligacoes.Add(Ligacao(pagina - 1, "prev"));

        resposta.Headers[CabecalhoTotal] = total.ToString(CultureInfo.InvariantCulture);

        if (ligacoes.Count > 0)
            resposta.Headers.Link = string.Join(", ", ligacoes);
    }
}
