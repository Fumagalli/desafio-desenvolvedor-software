using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using FluxoCaixa.Contracts;
namespace Lancamentos.Domain;

public sealed partial class Lancamento
{
    public const int TamanhoMaximoDescricao = 200;
    public const decimal ValorMaximo = 1_000_000.00m;
    public const int TamanhoMaximoOrigem = 50;
    public const int DiasRetroativosMaximos = 365;
    public const int DiasFuturosMaximos = 1;

    private Lancamento(Guid id, TipoLancamento tipo, decimal valor, DateOnly data, string? descricao, DateTimeOffset criadoEm, string? origem, Guid? estornoDe = null)
    {
        Origem = origem;
        EstornoDe = estornoDe;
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
    public Guid? EstornoDe { get; }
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

        RejeitarControle(descricao, "descricao");
        RejeitarFormatacaoInvisivel(descricao, "descricao");

        var descricaoNormalizada = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim();

        if (descricaoNormalizada?.Length > TamanhoMaximoDescricao)
            throw new DomainException("descricao", $"Descrição aceita no máximo {TamanhoMaximoDescricao} caracteres.");

        var canal = string.IsNullOrEmpty(origem) ? null : origem;

        if (canal is not null && !FormatoDaOrigem().IsMatch(canal))
            throw new DomainException("origem", $"Origem deve ter até {TamanhoMaximoOrigem} caracteres: letras minúsculas sem acento, dígitos e hífen, sem começar por hífen.");

        return new Lancamento(Guid.CreateVersion7(), tipo, valor + 0.00m, data, descricaoNormalizada, criadoEm, canal);
    }

    public static Lancamento Estornar(Lancamento original, DateTimeOffset criadoEm)
    {
        if (original.EstornoDe is not null)
            throw new EstornoInvalidoException("Um estorno não pode ser estornado.");

        var oposto = original.Tipo == TipoLancamento.Credito ? TipoLancamento.Debito : TipoLancamento.Credito;

        return new Lancamento(
            Guid.CreateVersion7(), oposto, original.Valor, original.Data, $"Estorno do lançamento {original.Id}", criadoEm, null, original.Id);
    }

    [GeneratedRegex(@"^[a-z0-9][a-z0-9-]{0,49}\z")]
    private static partial Regex FormatoDaOrigem();

    private static void RejeitarFormatacaoInvisivel(string? texto, string campo)
    {
        const int JuncaoDeEmoji = 0x200D;

        if (texto?.EnumerateRunes().Any(r => r.Value != JuncaoDeEmoji && Rune.GetUnicodeCategory(r) == UnicodeCategory.Format) is true)
            throw new DomainException(campo, $"O campo {campo} não aceita caracteres invisíveis de formatação.");
    }

    private static void RejeitarControle(string? texto, string campo)
    {
        if (texto?.Any(char.IsControl) is true)
            throw new DomainException(campo, $"O campo {campo} não aceita caracteres de controle.");
    }
}
