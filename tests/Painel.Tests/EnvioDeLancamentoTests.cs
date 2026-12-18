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

    [Fact]
    public async Task Data_padrao_acompanha_a_virada_da_meia_noite_ate_o_envio()
    {
        var relogio = new Relogio();
        var novo = new NovoLancamento(relogio) { Valor = 10m };

        relogio.Avancar(TimeSpan.FromMinutes(2));
        await _envio.EnviarAsync(novo);

        Assert.Equal(new DateOnly(2026, 12, 19), novo.Data);
    }

    [Fact]
    public void Data_escolhida_pelo_usuario_sobrevive_a_virada_e_ao_proximo_formulario()
    {
        var relogio = new Relogio();
        var novo = new NovoLancamento(relogio) { Data = new DateOnly(2026, 12, 1) };

        relogio.Avancar(TimeSpan.FromDays(1));

        Assert.Equal(new DateOnly(2026, 12, 1), novo.Proximo().Data);
    }

    [Fact]
    public async Task Reenvio_apos_timeout_na_virada_mantem_data_e_chave()
    {
        var relogio = new Relogio();
        var novo = new NovoLancamento(relogio) { Valor = 10m };
        _servidor.Status = null;

        await _envio.EnviarAsync(novo);
        relogio.Avancar(TimeSpan.FromMinutes(2));
        await _envio.EnviarAsync(novo);

        Assert.Equal(new DateOnly(2026, 12, 18), novo.Data);
        Assert.Equal(_servidor.Chaves[0], _servidor.Chaves[1]);
        Assert.Equal(new DateOnly(2026, 12, 19), novo.Proximo().Data);
    }

    [Fact]
    public async Task Valor_acima_do_maximo_e_recusado_sem_chamar_o_servidor()
    {
        _novo.Valor = 1_000_000.01m;

        var resultado = await _envio.EnviarAsync(_novo);

        Assert.Equal(["O valor máximo por lançamento é R$ 1.000.000,00."], resultado.Erros);
        Assert.Empty(_servidor.Chaves);
    }

    [Fact]
    public async Task Valor_igual_ao_maximo_e_enviado()
    {
        _novo.Valor = 1_000_000m;

        await _envio.EnviarAsync(_novo);

        Assert.Single(_servidor.Chaves);
    }

    [Fact]
    public async Task Todo_lancamento_informa_o_painel_como_origem()
    {
        await _envio.EnviarAsync(_novo);

        Assert.Contains("\"origem\":\"painel\"", Assert.Single(_servidor.Corpos));
    }

    private sealed class Relogio : TimeProvider
    {
        private DateTimeOffset _agora = new(2026, 12, 18, 23, 59, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => _agora;

        public void Avancar(TimeSpan tempo) => _agora += tempo;
    }

    private sealed class Servidor : HttpMessageHandler
    {
        public HttpStatusCode? Status { get; set; } = HttpStatusCode.Created;
        public List<string> Chaves { get; } = [];
        public List<string> Corpos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Corpos.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            Chaves.Add(Assert.Single(request.Headers.GetValues("Idempotency-Key")));

            return Status is { } status
                ? new HttpResponseMessage(status) { Content = new StringContent(Criado, Encoding.UTF8, "application/json") }
                : throw new TaskCanceledException();
        }
    }
}
