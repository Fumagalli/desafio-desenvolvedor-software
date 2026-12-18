using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Lancamentos.Domain;

namespace Lancamentos.Application;

public sealed record ChaveIdempotencia(string Chave, string Impressao, Guid LancamentoId)
{
    public const int TamanhoMaximo = 200;

    public static ChaveIdempotencia Para(string chave, Lancamento lancamento)
    {
        if (chave.Length > TamanhoMaximo)
            throw new DomainException("Idempotency-Key", $"Idempotency-Key aceita no máximo {TamanhoMaximo} caracteres.");

        var conteudo = string.Create(
            CultureInfo.InvariantCulture,
            $"{lancamento.Tipo}|{lancamento.Valor:0.00}|{lancamento.Data:yyyy-MM-dd}|{lancamento.Descricao}");

        if (lancamento.Origem is not null)
            conteudo += $"\u001f{lancamento.Origem}";

        return new ChaveIdempotencia(chave, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(conteudo))), lancamento.Id);
    }
}

public sealed class ChaveIdempotenciaDivergenteException()
    : Exception("A Idempotency-Key já foi usada com um corpo diferente.");

public sealed class ChaveIdempotenciaDuplicadaException(Exception causa)
    : Exception("A Idempotency-Key foi gravada por outra requisição.", causa);
