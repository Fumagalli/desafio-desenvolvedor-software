using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluxoCaixa.Contracts;
using Lancamentos.Application;
using Lancamentos.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Lancamentos.IntegrationTests;

public sealed class EstornoConcorrenteTests : IAsyncLifetime
{
    private static readonly string Data = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine")
        .WithUsername("guest")
        .WithPassword("guest")
        .Build();
    private readonly BarreiraDeConsulta _barreira = new(participantes: 2);
    private WebApplicationFactory<Program> _fabrica = null!;
    private HttpClient _cliente = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        _fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Lancamentos", _postgres.GetConnectionString())
            .UseSetting("ConnectionStrings:RabbitMq", _rabbit.GetConnectionString())
            .ConfigureTestServices(servicos =>
            {
                var original = servicos.Single(x => x.ServiceType == typeof(ILancamentoRepository));
                servicos.Remove(original);
                servicos.AddScoped<ILancamentoRepository>(provedor => new RepositorioComBarreira(
                    (ILancamentoRepository)ActivatorUtilities.CreateInstance(provedor, original.ImplementationType!), _barreira));
            }));
        _cliente = _fabrica.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _fabrica.DisposeAsync();
        await _postgres.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    [Fact]
    public async Task Duas_chamadas_que_passam_pela_consulta_antes_de_salvar_geram_um_so_estorno_e_um_so_evento()
    {
        using var criado = await _cliente.PostAsJsonAsync("/lancamentos", new { tipo = "Credito", valor = 12m, data = Data });
        var original = (await criado.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        _barreira.Armar();

        var respostas = await Task.WhenAll(
            _cliente.PostAsync($"/lancamentos/{original}/estorno", null),
            _cliente.PostAsync($"/lancamentos/{original}/estorno", null));

        Assert.True(_barreira.AmbosPassaramPelaConsulta);
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Created], respostas.Select(r => r.StatusCode).Order());
        var ids = await Task.WhenAll(respostas.Select(async r => (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid()));
        Assert.Single(ids.Distinct());
        Assert.Equal(2, (await _cliente.GetFromJsonAsync<JsonElement>($"/lancamentos?data={Data}")).GetArrayLength());
        await Task.Delay(TimeSpan.FromSeconds(5));
        var filas = await _rabbit.ExecAsync(["rabbitmqctl", "-q", "list_queues", "name", "messages", "--no-table-headers"]);
        Assert.Contains("consolidado-lancamento-registrado\t2", filas.Stdout);
    }

    private sealed class BarreiraDeConsulta(int participantes)
    {
        private readonly TaskCompletionSource _liberada = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _chegadas;
        private int _armada;

        public bool AmbosPassaramPelaConsulta => _liberada.Task.IsCompletedSuccessfully;

        public void Armar() => Volatile.Write(ref _armada, 1);

        public async Task AguardarAsync()
        {
            if (Volatile.Read(ref _armada) == 0)
                return;

            var posicao = Interlocked.Increment(ref _chegadas);

            if (posicao == participantes)
                _liberada.SetResult();

            if (posicao <= participantes)
                await _liberada.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
    }

    private sealed class RepositorioComBarreira(ILancamentoRepository interno, BarreiraDeConsulta barreira) : ILancamentoRepository
    {
        public void Adicionar(Lancamento lancamento) => interno.Adicionar(lancamento);

        public Task<Lancamento?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken) => interno.ObterPorIdAsync(id, cancellationToken);

        public Task<TotaisDoDia> TotalizarAsync(DateOnly data, CancellationToken cancellationToken) => interno.TotalizarAsync(data, cancellationToken);

        public Task<int> ContarPorDataAsync(DateOnly data, CancellationToken cancellationToken) => interno.ContarPorDataAsync(data, cancellationToken);

        public Task<IReadOnlyList<Lancamento>> ListarPorDataAsync(DateOnly data, int pagina, int tamanho, CancellationToken cancellationToken) =>
            interno.ListarPorDataAsync(data, pagina, tamanho, cancellationToken);

        public async Task<Lancamento?> ObterEstornoDeAsync(Guid original, CancellationToken cancellationToken)
        {
            var existente = await interno.ObterEstornoDeAsync(original, cancellationToken);
            await barreira.AguardarAsync();
            return existente;
        }
    }
}
