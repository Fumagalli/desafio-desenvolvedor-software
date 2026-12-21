using System.Net;
using System.Net.Http.Json;

namespace E2E;

[Trait("Category", "E2E")]
public sealed class FluxoDeCaixaTests(StackFixture stack) : IClassFixture<StackFixture>
{
    [Fact]
    public async Task Credito_e_debito_chegam_ao_saldo_consolidado()
    {
        var dia = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-20);

        await RegistrarAsync("Credito", 150.75m, dia);
        await RegistrarAsync("Debito", 40.25m, dia);

        await AguardarSaldoAsync(new SaldoDoDia(150.75m, 40.25m, 110.50m), dia);

        var reconciliacao = await ReconciliarAsync(dia);
        var esperado = new SaldoDoDia(150.75m, 40.25m, 110.50m);
        Assert.Equal(new Reconciliacao("ok", esperado, esperado), reconciliacao);
    }

    [Fact]
    public async Task Lancamento_e_aceito_com_o_consolidado_parado_e_o_saldo_converge_depois()
    {
        var dia = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-19);
        await Compose.ExecutarAsync("stop", "consolidado-api");

        try
        {
            using (var consulta = await stack.Consolidado.GetAsync($"saldos/{dia:yyyy-MM-dd}"))
                Assert.False(consulta.IsSuccessStatusCode);

            await RegistrarAsync("Credito", 80m, dia);
        }
        finally
        {
            await Compose.ExecutarAsync("start", "consolidado-api");
        }

        await stack.AguardarConsolidadoAsync();
        await AguardarSaldoAsync(new SaldoDoDia(80m, 0m, 80m), dia);
    }

    [Fact]
    public async Task Estorno_devolve_o_saldo_do_dia_ao_valor_anterior_e_a_reconciliacao_fecha()
    {
        var dia = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-18);

        await RegistrarAsync("Credito", 100m, dia);
        var idDoCredito = await RegistrarAsync("Credito", 60m, dia);
        await AguardarSaldoAsync(new SaldoDoDia(160m, 0m, 160m), dia);

        using (var estorno = await stack.Lancamentos.PostAsync($"lancamentos/{idDoCredito}/estorno", null))
        {
            Assert.Equal(HttpStatusCode.Created, estorno.StatusCode);
            var corpo = await estorno.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            Assert.Equal("Debito", corpo.GetProperty("tipo").GetString());
        }

        var esperado = new SaldoDoDia(160m, 60m, 100m);
        await AguardarSaldoAsync(esperado, dia);

        Assert.Equal(new Reconciliacao("ok", esperado, esperado), await ReconciliarAsync(dia));
    }

    private async Task<Reconciliacao?> ReconciliarAsync(DateOnly dia)
    {
        var chave = Environment.GetEnvironmentVariable("ADMIN_API_KEY");
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, $"admin/reconciliacao/{dia:yyyy-MM-dd}");
        requisicao.Headers.Add("X-Api-Key", string.IsNullOrEmpty(chave) ? "chave-local-desafio" : chave);

        using var resposta = await stack.Consolidado.SendAsync(requisicao);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return await resposta.Content.ReadFromJsonAsync<Reconciliacao>();
    }

    private async Task<Guid> RegistrarAsync(string tipo, decimal valor, DateOnly data)
    {
        using var resposta = await stack.Lancamentos.PostAsJsonAsync("lancamentos", new { tipo, valor, data });
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task AguardarSaldoAsync(SaldoDoDia esperado, DateOnly dia)
    {
        SaldoDoDia? ultimo = null;

        try
        {
            await Espera.AteAsync("saldo consolidado", async () =>
            {
                using var resposta = await stack.Consolidado.GetAsync($"saldos/{dia:yyyy-MM-dd}");

                if (resposta.IsSuccessStatusCode)
                    ultimo = await resposta.Content.ReadFromJsonAsync<SaldoDoDia>();

                return ultimo == esperado;
            });
        }
        catch (TimeoutException)
        {
            Assert.Equal(esperado, ultimo);
        }
    }

    private sealed record SaldoDoDia(decimal TotalCreditos, decimal TotalDebitos, decimal Saldo);

    private sealed record Reconciliacao(string Situacao, SaldoDoDia Consolidado, SaldoDoDia Lancamentos);
}
