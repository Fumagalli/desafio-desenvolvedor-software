using Consolidado.Application;
using Consolidado.Domain;
using FluxoCaixa.Contracts;

namespace Consolidado.Tests;

public class AplicarLancamentoHandlerTests
{
    private readonly FakeRepositorio _repositorio = new();

    [Theory]
    [InlineData(TipoLancamento.Credito, 10, 0)]
    [InlineData(TipoLancamento.Debito, 0, 10)]
    public async Task Converte_evento_em_movimento(TipoLancamento tipo, int credito, int debito)
    {
        await new AplicarLancamentoHandler(_repositorio).ExecutarAsync(Evento(tipo, 10m), CancellationToken.None);

        Assert.Equal(credito, _repositorio.Movimento!.Credito);
        Assert.Equal(debito, _repositorio.Movimento.Debito);
    }

    [Theory]
    [InlineData((TipoLancamento)99, 1)]
    [InlineData(TipoLancamento.Credito, 0)]
    public async Task Evento_invalido_falha_sem_gravar(TipoLancamento tipo, int valor)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            new AplicarLancamentoHandler(_repositorio).ExecutarAsync(Evento(tipo, valor), CancellationToken.None));

        Assert.Null(_repositorio.Movimento);
    }

    [Fact]
    public void Saldo_e_creditos_menos_debitos() =>
        Assert.Equal(-5m, new SaldoDiario(new DateOnly(2026, 12, 18), 10m, 15m).Saldo);

    private static LancamentoRegistrado Evento(TipoLancamento tipo, decimal valor) =>
        new(Guid.CreateVersion7(), new DateOnly(2026, 12, 18), tipo, valor, DateTimeOffset.UtcNow);

    private sealed class FakeRepositorio : ISaldoRepository
    {
        public Movimento? Movimento { get; private set; }

        public Task<bool> AplicarAsync(Movimento movimento, CancellationToken cancellationToken)
        {
            Movimento = movimento;
            return Task.FromResult(true);
        }

        public Task<SaldoDiario?> ObterAsync(DateOnly data, CancellationToken cancellationToken) =>
            Task.FromResult<SaldoDiario?>(null);
    }
}
