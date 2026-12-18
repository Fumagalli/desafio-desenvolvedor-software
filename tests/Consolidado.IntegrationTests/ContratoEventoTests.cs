using System.Text.Json;
using FluxoCaixa.Contracts;
using MassTransit.Serialization;

namespace Consolidado.IntegrationTests;

public sealed class ContratoEventoTests
{
    [Theory]
    [InlineData("Credito", TipoLancamento.Credito)]
    [InlineData("Debito", TipoLancamento.Debito)]
    public void Mensagem_com_tipo_em_texto_continua_legivel_e_o_formato_nao_muda(string texto, TipoLancamento esperado)
    {
        var json = $$"""{"lancamentoId":"019415f0-0000-7000-8000-000000000001","data":"2026-12-18","tipo":"{{texto}}","valor":10.5,"registradoEm":"2026-12-18T12:00:00+00:00"}""";

        var evento = JsonSerializer.Deserialize<LancamentoRegistrado>(json, SystemTextJsonMessageSerializer.Options)!;

        Assert.Equal(esperado, evento.Tipo);
        Assert.Contains($"\"tipo\":\"{texto}\"", JsonSerializer.Serialize(evento, SystemTextJsonMessageSerializer.Options).Replace(" ", "").Replace("\r", "").Replace("\n", ""));
    }
}
