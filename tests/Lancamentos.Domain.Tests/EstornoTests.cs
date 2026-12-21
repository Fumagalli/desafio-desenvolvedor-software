using FluxoCaixa.Contracts;
using Lancamentos.Domain;

namespace Lancamentos.Domain.Tests;

public class EstornoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(TipoLancamento.Credito, TipoLancamento.Debito)]
    [InlineData(TipoLancamento.Debito, TipoLancamento.Credito)]
    public void Estornar_gera_lancamento_de_tipo_oposto_com_mesmo_valor_e_mesma_data(TipoLancamento tipo, TipoLancamento oposto)
    {
        var original = Lancamento.Registrar(tipo, 10.50m, new DateOnly(2026, 12, 18), "venda", Agora, "caixa");

        var estorno = Lancamento.Estornar(original, Agora.AddHours(1));

        Assert.Equal(oposto, estorno.Tipo);
        Assert.Equal(original.Valor, estorno.Valor);
        Assert.Equal(original.Data, estorno.Data);
        Assert.Equal(original.Id, estorno.EstornoDe);
        Assert.Equal($"Estorno do lançamento {original.Id}", estorno.Descricao);
        Assert.Equal(Agora.AddHours(1), estorno.CriadoEm);
        Assert.NotEqual(original.Id, estorno.Id);
        Assert.Equal(0m, original.ValorComSinal + estorno.ValorComSinal);
    }

    [Fact]
    public void Estornar_nao_altera_o_original()
    {
        var original = Lancamento.Registrar(TipoLancamento.Credito, 10m, new DateOnly(2026, 12, 18), "venda", Agora);

        Lancamento.Estornar(original, Agora);

        Assert.Null(original.EstornoDe);
        Assert.Equal(TipoLancamento.Credito, original.Tipo);
        Assert.Equal("venda", original.Descricao);
    }

    [Fact]
    public void Lancamento_comum_nao_tem_estornoDe()
    {
        Assert.Null(Lancamento.Registrar(TipoLancamento.Credito, 1m, new DateOnly(2026, 12, 18), null, Agora).EstornoDe);
    }

    [Fact]
    public void Estornar_aceita_original_com_mais_de_365_dias()
    {
        var antigo = Lancamento.Registrar(TipoLancamento.Credito, 99m, new DateOnly(2025, 6, 1), null, new DateTimeOffset(2025, 6, 1, 9, 0, 0, TimeSpan.Zero));

        var estorno = Lancamento.Estornar(antigo, Agora);

        Assert.Equal(new DateOnly(2025, 6, 1), estorno.Data);
        Assert.Equal(TipoLancamento.Debito, estorno.Tipo);
    }

    [Fact]
    public void Estornar_um_estorno_e_recusado()
    {
        var original = Lancamento.Registrar(TipoLancamento.Credito, 10m, new DateOnly(2026, 12, 18), null, Agora);
        var estorno = Lancamento.Estornar(original, Agora);

        var erro = Assert.Throws<EstornoInvalidoException>(() => Lancamento.Estornar(estorno, Agora));

        Assert.Contains("estorno", erro.Message);
    }
}
