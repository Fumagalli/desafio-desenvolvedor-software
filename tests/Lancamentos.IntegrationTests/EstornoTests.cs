using System.Net;
using FluxoCaixa.Contracts;
using Lancamentos.Application;
using Lancamentos.Domain;
using Lancamentos.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Lancamentos.IntegrationTests;

public sealed class EstornoTests : IAsyncLifetime
{
    private static readonly string Data = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine")
        .WithUsername("guest")
        .WithPassword("guest")
        .Build();
    private WebApplicationFactory<Program> _fabrica = null!;
    private HttpClient _cliente = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        _fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Lancamentos", _postgres.GetConnectionString())
            .UseSetting("ConnectionStrings:RabbitMq", _rabbit.GetConnectionString()));
        _cliente = _fabrica.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _fabrica.DisposeAsync();
        await _postgres.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    [Fact]
    public async Task Primeiro_estorno_responde_201_com_location_e_lancamento_oposto()
    {
        var original = await CriarAsync("Credito", 25.5m);

        using var resposta = await _cliente.PostAsync($"/lancamentos/{original}/estorno", null);
        var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        Assert.Equal($"/lancamentos/{corpo.GetProperty("id").GetGuid()}", resposta.Headers.Location!.ToString());
        Assert.Equal("Debito", corpo.GetProperty("tipo").GetString());
        Assert.Equal(25.5m, corpo.GetProperty("valor").GetDecimal());
        Assert.Equal(Data, corpo.GetProperty("data").GetString());
        Assert.Equal(original, corpo.GetProperty("estornoDe").GetGuid());
        Assert.Equal($"Estorno do lançamento {original}", corpo.GetProperty("descricao").GetString());
    }

    [Fact]
    public async Task Lancamento_comum_devolve_estornoDe_nulo()
    {
        var original = await CriarAsync("Credito", 5m);

        var corpo = await _cliente.GetFromJsonAsync<JsonElement>($"/lancamentos/{original}");

        Assert.Equal(JsonValueKind.Null, corpo.GetProperty("estornoDe").ValueKind);
    }

    [Fact]
    public async Task Repeticao_responde_200_com_o_mesmo_estorno_e_sem_novo_evento()
    {
        var original = await CriarAsync("Debito", 7m);

        using var primeira = await _cliente.PostAsync($"/lancamentos/{original}/estorno", null);
        using var repetida = await _cliente.PostAsync($"/lancamentos/{original}/estorno", null);

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.OK, repetida.StatusCode);
        Assert.Equal(await primeira.Content.ReadAsStringAsync(), await repetida.Content.ReadAsStringAsync());
        Assert.Equal(2, await ContarAsync());
        Assert.Equal(2, await EventosNaFilaAsync());
    }

    [Fact]
    public async Task Chamadas_simultaneas_geram_um_so_estorno_e_um_so_evento()
    {
        var original = await CriarAsync("Credito", 3m);

        var respostas = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => _cliente.PostAsync($"/lancamentos/{original}/estorno", null)));

        Assert.Equal(1, respostas.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(19, respostas.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Single((await Task.WhenAll(respostas.Select(async r => (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid()))).Distinct());
        Assert.Equal(2, await ContarAsync());
        Assert.Equal(2, await EventosNaFilaAsync());
    }

    [Fact]
    public async Task Id_inexistente_devolve_404()
    {
        using var resposta = await _cliente.PostAsync($"/lancamentos/{Guid.NewGuid()}/estorno", null);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public async Task Estornar_um_estorno_devolve_422_com_problem_details()
    {
        var original = await CriarAsync("Credito", 4m);
        using var estorno = await _cliente.PostAsync($"/lancamentos/{original}/estorno", null);
        var idDoEstorno = (await estorno.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var resposta = await _cliente.PostAsync($"/lancamentos/{idDoEstorno}/estorno", null);
        var problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType!.MediaType);
        Assert.Equal(422, problema.GetProperty("status").GetInt32());
        Assert.Equal(2, await ContarAsync());
    }

    [Fact]
    public async Task Indice_unico_recusa_o_segundo_estorno_do_mesmo_lancamento()
    {
        var original = Lancamento.Registrar(TipoLancamento.Credito, 9m, DateOnly.FromDateTime(DateTime.UtcNow), null, DateTimeOffset.UtcNow);
        await using var escopo = _fabrica.Services.CreateAsyncScope();
        var contexto = escopo.ServiceProvider.GetRequiredService<LancamentosDbContext>();
        contexto.Lancamentos.Add(original);
        contexto.Lancamentos.Add(Lancamento.Estornar(original, DateTimeOffset.UtcNow));
        await contexto.SalvarAsync(CancellationToken.None);

        contexto.Lancamentos.Add(Lancamento.Estornar(original, DateTimeOffset.UtcNow));

        await Assert.ThrowsAsync<EstornoDuplicadoException>(() => contexto.SalvarAsync(CancellationToken.None));
    }

    private async Task<Guid> CriarAsync(string tipo, decimal valor)
    {
        using var resposta = await _cliente.PostAsJsonAsync("/lancamentos", new { tipo, valor, data = Data });
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task<int> ContarAsync() =>
        (await _cliente.GetFromJsonAsync<JsonElement>($"/lancamentos?data={Data}")).GetArrayLength();

    private async Task<int> EventosNaFilaAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(5));
        var filas = await _rabbit.ExecAsync(["rabbitmqctl", "-q", "list_queues", "name", "messages", "--no-table-headers"]);
        var linha = filas.Stdout.Split('\n').Single(l => l.StartsWith("consolidado-lancamento-registrado\t", StringComparison.Ordinal));
        return int.Parse(linha.Split('\t')[1], System.Globalization.CultureInfo.InvariantCulture);
    }
}
