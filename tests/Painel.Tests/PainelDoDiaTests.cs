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
        public TaskCompletionSource? Reter { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Reter is { } retencao)
                await retencao.Task;

            var saldo = request.RequestUri!.AbsolutePath.Contains("saldos");
            var corpo = saldo
                ? $$"""{"data":"2026-12-18","totalCreditos":{{Saldo}},"totalDebitos":0,"saldo":{{Saldo}}}"""
                : "[]";

            return new HttpResponseMessage(Falhar ? HttpStatusCode.BadGateway : HttpStatusCode.OK)
            {
                Content = new StringContent(corpo, Encoding.UTF8, "application/json")
            };
        }
    }
}
