using System.Text.Json;
using System.Text.Json.Nodes;
using FluxoCaixa.Contracts;
using MassTransit.Serialization;

namespace Consolidado.IntegrationTests;

public sealed class ContratoEventoTests
{
    private static readonly Guid Id = Guid.Parse("019415f0-0000-7000-8000-000000000001");
    private static readonly DateOnly Data = new(2026, 12, 18);
    private static readonly DateTimeOffset RegistradoEm = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private static string Json(string tipo) =>
        $$"""{"lancamentoId":"019415f0-0000-7000-8000-000000000001","data":"2026-12-18","tipo":"{{tipo}}","valor":"10.5","registradoEm":"2026-12-18T12:00:00+00:00","origem":"painel"}""";

    [Theory]
    [InlineData("Credito", TipoLancamento.Credito)]
    [InlineData("Debito", TipoLancamento.Debito)]
    public void Mensagem_publicada_continua_legivel_em_todos_os_campos(string texto, TipoLancamento tipo)
    {
        var evento = JsonSerializer.Deserialize<LancamentoRegistrado>(Json(texto), SystemTextJsonMessageSerializer.Options)!;

        Assert.Equal(Id, evento.LancamentoId);
        Assert.Equal(Data, evento.Data);
        Assert.Equal(tipo, evento.Tipo);
        Assert.Equal(10.5m, evento.Valor);
        Assert.Equal(RegistradoEm, evento.RegistradoEm);
        Assert.Equal("painel", evento.Origem);
    }

    [Fact]
    public void Mensagem_antiga_sem_origem_continua_legivel()
    {
        var antiga = Json("Credito").Replace(",\"origem\":\"painel\"", string.Empty);

        var evento = JsonSerializer.Deserialize<LancamentoRegistrado>(antiga, SystemTextJsonMessageSerializer.Options)!;

        Assert.DoesNotContain("origem", antiga);
        Assert.Null(evento.Origem);
        Assert.Equal(10.5m, evento.Valor);
    }

    [Theory]
    [InlineData("Credito", TipoLancamento.Credito)]
    [InlineData("Debito", TipoLancamento.Debito)]
    public void Evento_serializado_mantem_o_formato_publicado(string texto, TipoLancamento tipo)
    {
        var evento = new LancamentoRegistrado(Id, Data, tipo, 10.5m, RegistradoEm, "painel");

        var serializado = JsonSerializer.Serialize(evento, SystemTextJsonMessageSerializer.Options);

        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(Json(texto)), JsonNode.Parse(serializado)),
            $"Formato do evento mudou: {serializado}");
    }
}
