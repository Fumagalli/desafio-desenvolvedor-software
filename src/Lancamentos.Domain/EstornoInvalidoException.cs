namespace Lancamentos.Domain;

public sealed class EstornoInvalidoException(string mensagem) : Exception(mensagem);
