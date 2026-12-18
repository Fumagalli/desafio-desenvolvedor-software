using System.Net;
using System.Text;
using Painel.Servicos;

namespace Painel.Tests;

public class EnvioDeLancamentoTests
{
    private const string Criado =
        """{ "id": "00000000-0000-0000-0000-000000000001", "tipo": "Credito", "valor": 10.00, "data": "2026-12-18", "criadoEm": "2026-12-18T12:00:00Z" }""";

    private readonly Servidor _servidor = new();
    private readonly EnvioDeLancamento _envio;
    private readonly NovoLancamento _novo = new() { Valor = 10m };

    public EnvioDeLancamentoTests() =>
        _envio = new(new LancamentosApi(new HttpClient(_servidor) { BaseAddress = new Uri("http://painel/") }));

    [Fact]
    public async Task Reenvio_apos_timeout_usa_a_mesma_chave()
    {
        _servidor.Status = null;
        await _envio.EnviarAsync(_novo);
        _servidor.Status = HttpStatusCode.Created;
        await _envio.EnviarAsync(_novo);

        Assert.Equal(_servidor.Chaves[0], _servidor.Chaves[1]);
    }

    [Fact]
    public async Task Formulario_alterado_gera_chave_nova()
    {
        _servidor.Status = null;
        await _envio.EnviarAsync(_novo);
        _novo.Valor = 11m;
        await _envio.EnviarAsync(_novo);

        Assert.NotEqual(_servidor.Chaves[0], _servidor.Chaves[1]);
    }

    [Fact]
    public async Task Envio_igual_depois_de_um_sucesso_gera_chave_nova()
    {
        await _envio.EnviarAsync(_novo);
        await _envio.EnviarAsync(_novo);

        Assert.NotEqual(_servidor.Chaves[0], _servidor.Chaves[1]);
    }

    [Fact]
    public async Task Chave_divergente_vira_mensagem_amigavel_e_e_descartada()
    {
        _servidor.Status = HttpStatusCode.UnprocessableEntity;

        var resultado = await _envio.EnviarAsync(_novo);
        await _envio.EnviarAsync(_novo);

        Assert.Equal(["Este envio já foi registrado com outros dados. Confira a lista antes de enviar de novo."], resultado.Erros);
        Assert.NotEqual(_servidor.Chaves[0], _servidor.Chaves[1]);
    }

    private sealed class Servidor : HttpMessageHandler
    {
        public HttpStatusCode? Status { get; set; } = HttpStatusCode.Created;
        public List<string> Chaves { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Chaves.Add(Assert.Single(request.Headers.GetValues("Idempotency-Key")));

            return Status is { } status
                ? Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(Criado, Encoding.UTF8, "application/json") })
                : throw new TaskCanceledException();
        }
    }
}
