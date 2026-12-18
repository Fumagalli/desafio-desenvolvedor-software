using FluxoCaixa.Contracts;
using Lancamentos.Domain;

namespace Lancamentos.Domain.Tests;

public class LancamentoTests
{
    private static readonly DateOnly Data = new(2026, 12, 18);
    private static readonly DateTimeOffset Agora = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(TipoLancamento.Credito)]
    [InlineData(TipoLancamento.Debito)]
    public void Registrar_com_dados_validos_cria_lancamento(TipoLancamento tipo)
    {
        var lancamento = Lancamento.Registrar(tipo, 10.50m, Data, "  venda  ", Agora);

        Assert.NotEqual(Guid.Empty, lancamento.Id);
        Assert.Equal(tipo, lancamento.Tipo);
        Assert.Equal(10.50m, lancamento.Valor);
        Assert.Equal(Data, lancamento.Data);
        Assert.Equal("venda", lancamento.Descricao);
        Assert.Equal(Agora, lancamento.CriadoEm);
    }

    [Theory]
    [InlineData(TipoLancamento.Credito, 10)]
    [InlineData(TipoLancamento.Debito, -10)]
    public void ValorComSinal_reflete_o_tipo(TipoLancamento tipo, int esperado)
    {
        var lancamento = Lancamento.Registrar(tipo, 10m, Data, null, Agora);

        Assert.Equal(esperado, lancamento.ValorComSinal);
    }

    [Fact]
    public void Registrar_aceita_os_limites()
    {
        var descricao = new string('a', Lancamento.TamanhoMaximoDescricao);

        var minimo = Lancamento.Registrar(TipoLancamento.Credito, 0.01m, Data, descricao, Agora);
        var maximo = Lancamento.Registrar(TipoLancamento.Credito, Lancamento.ValorMaximo, Data, null, Agora);

        Assert.Equal(0.01m, minimo.Valor);
        Assert.Equal(descricao, minimo.Descricao);
        Assert.Equal(1_000_000.00m, maximo.Valor);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.001")]
    [InlineData("1000000.01")]
    public void Registrar_com_valor_invalido_falha(string valor)
    {
        var excecao = Assert.Throws<DomainException>(() => Lancamento.Registrar(
            TipoLancamento.Credito, decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture), Data, null, Agora));

        Assert.Equal("valor", excecao.Campo);
    }

    [Fact]
    public void Registrar_com_tipo_desconhecido_falha()
    {
        var excecao = Assert.Throws<DomainException>(() =>
            Lancamento.Registrar((TipoLancamento)99, 1m, Data, null, Agora));

        Assert.Equal("tipo", excecao.Campo);
    }

    [Theory]
    [InlineData(-365)]
    [InlineData(1)]
    public void Registrar_aceita_os_limites_da_janela_de_data(int dias)
    {
        var lancamento = Lancamento.Registrar(TipoLancamento.Credito, 1m, Data.AddDays(dias), null, Agora);

        Assert.Equal(Data.AddDays(dias), lancamento.Data);
    }

    [Theory]
    [InlineData(-366)]
    [InlineData(2)]
    public void Registrar_fora_da_janela_de_data_falha(int dias)
    {
        var excecao = Assert.Throws<DomainException>(() =>
            Lancamento.Registrar(TipoLancamento.Credito, 1m, Data.AddDays(dias), null, Agora));

        Assert.Equal("data", excecao.Campo);
    }

    [Fact]
    public void Janela_de_data_usa_o_dia_em_utc()
    {
        var noiteEmBrasilia = new DateTimeOffset(2026, 12, 18, 23, 0, 0, TimeSpan.FromHours(-3));

        var lancamento = Lancamento.Registrar(TipoLancamento.Credito, 1m, Data.AddDays(2), null, noiteEmBrasilia);

        Assert.Equal(Data.AddDays(2), lancamento.Data);
    }

    [Theory]
    [InlineData("linha\nnova", null, "descricao")]
    [InlineData("tab\taqui", null, "descricao")]
    [InlineData("\nna borda", null, "descricao")]
    [InlineData("\t", null, "descricao")]
    [InlineData("nulo\u0000", null, "descricao")]
    public void Registrar_com_caractere_de_controle_falha(string? descricao, string? origem, string campo)
    {
        var excecao = Assert.Throws<DomainException>(() =>
            Lancamento.Registrar(TipoLancamento.Credito, 1m, Data, descricao, Agora, origem));

        Assert.Equal(campo, excecao.Campo);
    }

    [Theory]
    [InlineData("venda \u202E adnev")]
    [InlineData("ven\u200Bda")]
    [InlineData("\uFEFFvenda")]
    public void Registrar_com_caractere_invisivel_de_formatacao_falha(string descricao)
    {
        var excecao = Assert.Throws<DomainException>(() =>
            Lancamento.Registrar(TipoLancamento.Credito, 1m, Data, descricao, Agora));

        Assert.Equal("descricao", excecao.Campo);
    }

    [Theory]
    [InlineData("família \U0001F468\u200D\U0001F469\u200D\U0001F467")]
    [InlineData("coração \u2764\uFE0F")]
    public void Registrar_aceita_emoji_composto(string descricao)
    {
        var lancamento = Lancamento.Registrar(TipoLancamento.Credito, 1m, Data, descricao, Agora);

        Assert.Equal(descricao, lancamento.Descricao);
    }

    [Fact]
    public void Registrar_aceita_acentos_e_pontuacao()
    {
        var lancamento = Lancamento.Registrar(TipoLancamento.Credito, 1m, Data, "Pão, café — balcão nº 2", Agora);

        Assert.Equal("Pão, café — balcão nº 2", lancamento.Descricao);
    }

    [Theory]
    [InlineData("painel")]
    [InlineData("api")]
    [InlineData("pdv-03")]
    [InlineData("3")]
    [InlineData("a2345678901234567890123456789012345678901234567890")]
    [InlineData(null)]
    [InlineData("")]
    public void Registrar_aceita_identificador_de_canal_ou_origem_ausente(string? origem)
    {
        var lancamento = Lancamento.Registrar(TipoLancamento.Credito, 1m, Data, null, Agora, origem);

        Assert.Equal(string.IsNullOrEmpty(origem) ? null : origem, lancamento.Origem);
    }

    [Theory]
    [InlineData("Painel")]
    [InlineData("meu painel")]
    [InlineData(" painel")]
    [InlineData("   ")]
    [InlineData("balcão")]
    [InlineData("pai\rnel")]
    [InlineData("painel\n")]
    [InlineData("-painel")]
    [InlineData("pdv_03")]
    [InlineData("a23456789012345678901234567890123456789012345678901")]
    public void Registrar_com_origem_fora_do_formato_falha(string origem)
    {
        var excecao = Assert.Throws<DomainException>(() =>
            Lancamento.Registrar(TipoLancamento.Credito, 1m, Data, null, Agora, origem));

        Assert.Equal("origem", excecao.Campo);
    }

    [Fact]
    public void Registrar_sem_data_falha()
    {
        var excecao = Assert.Throws<DomainException>(() =>
            Lancamento.Registrar(TipoLancamento.Credito, 1m, default, null, Agora));

        Assert.Equal("data", excecao.Campo);
    }

    [Fact]
    public void Registrar_com_descricao_longa_falha()
    {
        var excecao = Assert.Throws<DomainException>(() => Lancamento.Registrar(
            TipoLancamento.Credito, 1m, Data, new string('a', Lancamento.TamanhoMaximoDescricao + 1), Agora));

        Assert.Equal("descricao", excecao.Campo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Registrar_com_descricao_vazia_guarda_nulo(string? descricao)
    {
        var lancamento = Lancamento.Registrar(TipoLancamento.Debito, 1m, Data, descricao, Agora);

        Assert.Null(lancamento.Descricao);
    }
}
