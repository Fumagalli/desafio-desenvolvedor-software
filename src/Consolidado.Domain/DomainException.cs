namespace Consolidado.Domain;

public sealed class DomainException(string mensagem) : Exception(mensagem);
