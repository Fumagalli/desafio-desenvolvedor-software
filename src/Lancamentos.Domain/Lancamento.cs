using System.Globalization;
using FluxoCaixa.Contracts;
namespace Lancamentos.Domain;

public sealed class Lancamento
{
    public const int TamanhoMaximoDescricao = 200;
    public const decimal ValorMaximo = 1_000_000.00m;
    public const int TamanhoMaximoOrigem = 50;
    public const int DiasRetroativosMaximos = 365;
    public const int DiasFuturosMaximos = 1;

    private Lancamento(Guid id, TipoLancamento tipo, decimal valor, DateOnly data, string? descricao, DateTimeOffset criadoEm, string? origem)
    {
        Origem = origem;
        Id = id;
        Tipo = tipo;
        Valor = valor;
        Data = data;
        Descricao = descricao;
        CriadoEm = criadoEm;
    }

    public Guid Id { get; }
    public TipoLancamento Tipo { get; }
    public decimal Valor { get; }
    public DateOnly Data { get; }
    public string? Descricao { get; }
    public DateTimeOffset CriadoEm { get; }
    public string? Origem { get; }
    public decimal ValorComSinal => Tipo == TipoLancamento.Debito ? -Valor : Valor;

    public static Lancamento Registrar(
        TipoLancamento tipo, decimal valor, DateOnly data, string? descricao, DateTimeOffset criadoEm, string? origem = null)
    {
        if (!Enum.IsDefined(tipo))
            throw new DomainException("tipo", "Tipo deve ser Credito ou Debito.");

        if (valor <= 0 || valor > ValorMaximo || decimal.Round(valor, 2) != valor)
            throw new DomainException("valor", string.Create(CultureInfo.InvariantCulture, $"Valor deve ser positivo, até {ValorMaximo:0.00}, com no máximo 2 casas decimais."));

        if (data == default)
            throw new DomainException("data", "Data é obrigatória.");

        var hoje = DateOnly.FromDateTime(criadoEm.UtcDateTime);

        if (data < hoje.AddDays(-DiasRetroativosMaximos) || data > hoje.AddDays(DiasFuturosMaximos))
            throw new DomainException("data", $"Data deve estar entre {DiasRetroativosMaximos} dias atrás e {DiasFuturosMaximos} dia à frente, em UTC.");

        var descricaoNormalizada = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim();

        if (descricaoNormalizada?.Length > TamanhoMaximoDescricao)
            throw new DomainException("descricao", $"Descrição aceita no máximo {TamanhoMaximoDescricao} caracteres.");

        var origemNormalizada = string.IsNullOrWhiteSpace(origem) ? null : origem.Trim();

        if (origemNormalizada?.Length > TamanhoMaximoOrigem)
            throw new DomainException("origem", $"Origem aceita no máximo {TamanhoMaximoOrigem} caracteres.");

        return new Lancamento(Guid.CreateVersion7(), tipo, valor + 0.00m, data, descricaoNormalizada, criadoEm, origemNormalizada);
    }
}
