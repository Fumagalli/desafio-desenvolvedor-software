namespace Lancamentos.Domain;

public sealed class DomainException(string campo, string mensagem) : Exception(mensagem)
{
    public string Campo { get; } = campo;
}
