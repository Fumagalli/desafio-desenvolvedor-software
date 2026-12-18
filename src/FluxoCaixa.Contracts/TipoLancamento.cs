using System.Text.Json.Serialization;

namespace FluxoCaixa.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<TipoLancamento>))]
public enum TipoLancamento
{
    Credito = 1,
    Debito = 2
}
