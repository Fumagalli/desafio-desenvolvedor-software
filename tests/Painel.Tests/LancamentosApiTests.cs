using System.Net;
using System.Text;
using Painel.Servicos;

namespace Painel.Tests;

public class LancamentosApiTests
{
    [Fact]
    public async Task Erros_de_validacao_do_ProblemDetails_chegam_ao_usuario()
    {
        var api = Api(HttpStatusCode.BadRequest, """{ "title": "Erro", "errors": { "valor": ["Valor inválido."] } }""");

        var resultado = await api.RegistrarAsync(new NovoLancamento(), "chave");

        Assert.False(resultado.Sucesso);
        Assert.Equal(["Valor inválido."], resultado.Erros);
    }

    [Fact]
    public async Task Resposta_de_erro_sem_json_vira_mensagem_com_o_status()
    {
        var api = Api(HttpStatusCode.BadGateway, "<html></html>");

        var resultado = await api.ListarAsync(new DateOnly(2026, 12, 18));

        Assert.Equal(["Falha no servidor (HTTP 502)."], resultado.Erros);
    }

    [Fact]
    public async Task Listagem_usa_caminho_relativo_a_base_do_painel()
    {
        var resposta = new RespostaFixa(HttpStatusCode.OK, "[]");
        var api = new LancamentosApi(new HttpClient(resposta) { BaseAddress = new Uri("http://painel/app/") });

        await api.ListarAsync(new DateOnly(2026, 12, 18));

        Assert.Equal("http://painel/app/api/lancamentos/lancamentos?data=2026-12-18&pagina=1&tamanho=50", resposta.Endereco);
    }

    [Fact]
    public async Task Timeout_orienta_a_reenviar_sem_alterar_o_formulario()
    {
        var api = new LancamentosApi(new HttpClient(new SemResposta()) { BaseAddress = new Uri("http://painel/") });

        var resultado = await api.RegistrarAsync(new NovoLancamento(), "chave");

        Assert.Equal(["O servidor demorou demais para responder. Reenvie sem alterar o formulário: o lançamento não será duplicado."], resultado.Erros);
    }

    private static LancamentosApi Api(HttpStatusCode status, string corpo) =>
        new(new HttpClient(new RespostaFixa(status, corpo)) { BaseAddress = new Uri("http://painel/") });

    private sealed class SemResposta : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new TaskCanceledException();
    }

    private sealed class RespostaFixa(HttpStatusCode status, string corpo) : HttpMessageHandler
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
