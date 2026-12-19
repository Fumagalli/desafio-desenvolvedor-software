using System.Net;
using System.Text;
using Painel.Servicos;

namespace Painel.Tests;

public class PainelDoDiaTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 18);

    private readonly Servidor _servidor = new();
    private readonly Relogio _relogio = new();
    private readonly PainelDoDia _painel;

    public PainelDoDiaTests()
    {
        var http = new HttpClient(_servidor) { BaseAddress = new Uri("http://painel/") };
        _painel = new PainelDoDia(new LancamentosApi(http), new ConsolidadoApi(http), _relogio);
    }

    [Fact]
    public async Task Vence_cinco_segundos_depois_do_ultimo_pedido()
    {
        await _painel.SelecionarAsync(Hoje);

        _relogio.Avancar(4);
        Assert.False(_painel.Vencido);
        Assert.Equal(4, _painel.SegundosDesdeOSaldo);

        _relogio.Avancar(1);
        Assert.True(_painel.Vencido);
    }

    [Fact]
    public async Task Falha_na_atualizacao_mantem_o_ultimo_saldo()
    {
        await _painel.SelecionarAsync(Hoje);
        _servidor.Falhar = true;
        _relogio.Avancar(5);

        await _painel.AtualizarAsync();

        Assert.Equal(10m, _painel.Saldo?.Saldo);
        Assert.Equal(5, _painel.SegundosDesdeOSaldo);
        Assert.Contains("Saldo não atualizado; exibindo o último recebido.", _painel.Avisos);
    }

    [Fact]
    public async Task Resposta_de_um_dia_anterior_e_descartada()
    {
        _servidor.Reter = new TaskCompletionSource();
        var antiga = _painel.SelecionarAsync(Hoje);
        var retida = _servidor.Reter;
        _servidor.Reter = null;

        await _painel.SelecionarAsync(Hoje.AddDays(1));
        _servidor.Saldo = 99;
        retida.SetResult();
        await antiga;

        Assert.Equal(10m, _painel.Saldo?.Saldo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    public async Task Sem_paginacao_ate_uma_pagina(int total)
    {
        _servidor.Total = total;

        await _painel.SelecionarAsync(Hoje);

        Assert.False(_painel.Paginado);
        Assert.Empty(_painel.ResumoDaPagina);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-5")]
    public async Task Sem_total_valido_mostra_a_lista_sem_paginacao(string? cabecalho)
    {
        _servidor.Total = 120;
        _servidor.CabecalhoDoTotal = () => cabecalho;

        await _painel.SelecionarAsync(Hoje);

        Assert.Equal(50, _painel.Lancamentos?.Count);
        Assert.Equal(50, _painel.Total);
        Assert.False(_painel.Paginado);
        Assert.False(_painel.TemAnterior);
        Assert.False(_painel.TemProxima);
        Assert.Empty(_painel.ResumoDaPagina);
    }

    [Fact]
    public async Task Navega_entre_as_paginas_e_desabilita_as_pontas()
    {
        _servidor.Total = 120;
        await _painel.SelecionarAsync(Hoje);

        Assert.Equal("Mostrando 1–50 de 120", _painel.ResumoDaPagina);
        Assert.False(_painel.TemAnterior);
        Assert.True(_painel.TemProxima);

        await _painel.IrParaAsync(3);

        Assert.Equal("Mostrando 101–120 de 120", _painel.ResumoDaPagina);
        Assert.True(_painel.TemAnterior);
        Assert.False(_painel.TemProxima);

        await _painel.IrParaAsync(2);

        Assert.Equal("Mostrando 51–100 de 120", _painel.ResumoDaPagina);
    }

    [Fact]
    public async Task Atualizacao_automatica_mantem_a_pagina()
    {
        _servidor.Total = 120;
        await _painel.SelecionarAsync(Hoje);
        await _painel.IrParaAsync(2);

        await _painel.AtualizarAsync();

        Assert.Equal(2, _painel.Pagina);
        Assert.Equal(2, _servidor.UltimaPaginaPedida);
    }

    [Fact]
    public async Task Total_menor_leva_para_a_ultima_pagina_valida()
    {
        _servidor.Total = 120;
        await _painel.SelecionarAsync(Hoje);
        await _painel.IrParaAsync(3);
        _servidor.Total = 60;

        await _painel.AtualizarAsync();

        Assert.Equal("Mostrando 51–60 de 60", _painel.ResumoDaPagina);
    }

    [Fact]
    public async Task Trocar_o_dia_volta_para_a_primeira_pagina()
    {
        _servidor.Total = 120;
        await _painel.SelecionarAsync(Hoje);
        await _painel.IrParaAsync(3);

        await _painel.SelecionarAsync(Hoje.AddDays(1));

        Assert.Equal(1, _painel.Pagina);
        Assert.Equal(1, _servidor.UltimaPaginaPedida);
    }

    [Fact]
    public async Task Falha_ao_navegar_mantem_a_pagina_exibida()
    {
        _servidor.Total = 120;
        await _painel.SelecionarAsync(Hoje);
        _servidor.Falhar = true;

        await _painel.IrParaAsync(2);

        Assert.Equal("Mostrando 1–50 de 120", _painel.ResumoDaPagina);
    }

    private sealed class Relogio : TimeProvider
    {
        private long _agora;

        public override long TimestampFrequency => 1;

        public override long GetTimestamp() => _agora;

        public void Avancar(int segundos) => _agora += segundos;
    }

    private sealed class Servidor : HttpMessageHandler
    {
        public bool Falhar { get; set; }
        public int Saldo { get; set; } = 10;
        public int Total { get; set; }
        public Func<string?>? CabecalhoDoTotal { get; set; }
        public int UltimaPaginaPedida { get; private set; }
        public TaskCompletionSource? Reter { get; set; }

        private string Listar(Uri endereco)
        {
            UltimaPaginaPedida = int.Parse(endereco.Query.Split("pagina=")[1].Split('&')[0]);
            var quantidade = Math.Clamp(Total - (UltimaPaginaPedida - 1) * 50, 0, 50);
            var item = """{"id":"00000000-0000-0000-0000-000000000001","tipo":"Credito","valor":1,"data":"2026-12-18","criadoEm":"2026-12-18T12:00:00Z"}""";
            return $"[{string.Join(',', Enumerable.Repeat(item, quantidade))}]";
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Reter is { } retencao)
                await retencao.Task;

            var saldo = request.RequestUri!.AbsolutePath.Contains("saldos");
            var corpo = saldo
                ? $$"""{"data":"2026-12-18","totalCreditos":{{Saldo}},"totalDebitos":0,"saldo":{{Saldo}}}"""
                : Listar(request.RequestUri);

            var resposta = new HttpResponseMessage(Falhar ? HttpStatusCode.BadGateway : HttpStatusCode.OK)
            {
                Content = new StringContent(corpo, Encoding.UTF8, "application/json")
            };

            var total = CabecalhoDoTotal is null ? Total.ToString() : CabecalhoDoTotal();

            if (!saldo && total is not null)
                resposta.Headers.TryAddWithoutValidation("X-Total-Count", total);

            return resposta;
        }
    }
}
