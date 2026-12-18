using System.Net;
using System.Text;
using Painel.Servicos;

namespace Painel.Tests;

public class AutoscalerApiTests
{
    [Fact]
    public async Task Status_e_lido_do_endpoint_relativo()
    {
        var resposta = new Fixa(HttpStatusCode.OK,
            """{"replicas":2,"replicasMin":1,"replicasMax":4,"rpsPorReplica":150,"filaLimite":100,"requisicoesPorSegundo":12.5,"mensagensNaFila":3,"ultimaDecisao":"manter","atualizadoEm":"2026-12-18T12:00:00Z","eventos":[{"em":"2026-12-18T12:00:00Z","mensagem":"ok"}]}""");

        var resultado = await Api(resposta).ObterStatusAsync();

        Assert.Equal("http://painel/api/autoscaler/status", resposta.Endereco);
        Assert.Equal(2, resultado.Valor?.Replicas);
        Assert.False(resultado.Valor?.CargaAlta);
        Assert.Single(resultado.Valor!.EventosRecentes);
    }

    [Fact]
    public async Task Endpoint_fora_do_ar_nao_lanca_excecao()
    {
        var resultado = await Api(new Fixa(HttpStatusCode.BadGateway, "<html></html>")).ObterStatusAsync();

        Assert.False(resultado.Sucesso);
        Assert.Null(resultado.Valor);
    }

    [Theory]
    [InlineData(2, 300, 100, false)]
    [InlineData(2, 301, 0, true)]
    [InlineData(2, 0, 101, true)]
    public void Alerta_de_carga_segue_os_limites(int replicas, double porSegundo, int fila, bool esperado)
    {
        var status = new StatusAutoscaler(replicas, 1, 4, 150, 100, porSegundo, fila, null, default, null);

        Assert.Equal(esperado, status.CargaAlta);
    }

    [Fact]
    public void Sem_os_limites_informados_nao_ha_alerta_de_carga()
    {
        var status = new StatusAutoscaler(1, 1, 4, 0, 0, 500, 500, null, default, null);

        Assert.False(status.CargaAlta);
    }

    [Theory]
    [InlineData(15, null)]
    [InlineData(16, 16)]
    public void Autoscaler_sem_atualizar_ha_mais_de_15s_aparece_como_parado(int atraso, int? esperado)
    {
        var agora = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
        var status = new StatusAutoscaler(1, 1, 4, 150, 100, 0, 0, null, agora.AddSeconds(-atraso), null);

        Assert.Equal(esperado, status.SegundosParado(agora));
    }

    private static AutoscalerApi Api(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://painel/") });

    private sealed class Fixa(HttpStatusCode status, string corpo) : HttpMessageHandler
    {
        public string? Endereco { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Endereco = request.RequestUri?.AbsoluteUri;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(corpo, Encoding.UTF8, "application/json")
            });
        }
    }
}
