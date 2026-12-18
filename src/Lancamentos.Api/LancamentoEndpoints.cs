using Lancamentos.Application;
using Lancamentos.Domain;

namespace Lancamentos.Api;

public sealed record RegistrarLancamentoRequest(TipoLancamento Tipo, decimal Valor, DateOnly Data, string? Descricao);

public sealed record LancamentoResponse(Guid Id, TipoLancamento Tipo, decimal Valor, DateOnly Data, string? Descricao, DateTimeOffset CriadoEm)
{
    public static LancamentoResponse De(Lancamento lancamento) => new(
        lancamento.Id, lancamento.Tipo, lancamento.Valor, lancamento.Data, lancamento.Descricao, lancamento.CriadoEm);
}

internal static class LancamentoEndpoints
{
    private const int TamanhoMaximoPagina = 200;

    public static void MapLancamentos(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/lancamentos");

        grupo.MapPost("/", async (RegistrarLancamentoRequest request, RegistrarLancamentoHandler handler, CancellationToken cancellationToken) =>
        {
            var comando = new RegistrarLancamentoCommand(request.Tipo, request.Valor, request.Data, request.Descricao);
            var lancamento = await handler.ExecutarAsync(comando, cancellationToken);
            return Results.Created($"/lancamentos/{lancamento.Id}", LancamentoResponse.De(lancamento));
        });

        grupo.MapGet("/{id:guid}", async (Guid id, ILancamentoRepository repositorio, CancellationToken cancellationToken) =>
            await repositorio.ObterPorIdAsync(id, cancellationToken) is { } lancamento
                ? Results.Ok(LancamentoResponse.De(lancamento))
                : Results.NotFound());

        grupo.MapGet("/", async (DateOnly data, ILancamentoRepository repositorio, CancellationToken cancellationToken, int pagina = 1, int tamanho = 50) =>
        {
            var lancamentos = await repositorio.ListarPorDataAsync(
                data, Math.Max(pagina, 1), Math.Clamp(tamanho, 1, TamanhoMaximoPagina), cancellationToken);
            return Results.Ok(lancamentos.Select(LancamentoResponse.De));
        });
    }
}
