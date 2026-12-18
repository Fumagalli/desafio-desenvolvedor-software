using System.Net;

namespace Painel.Servicos;

public sealed class EnvioDeLancamento(LancamentosApi api)
{
    private Tentativa? _pendente;

    public async Task<Resultado<Lancamento>> EnviarAsync(NovoLancamento novo)
    {
        var conteudo = (novo.Tipo, novo.Valor, novo.Data, novo.Descricao);

        if (_pendente is null || _pendente.Conteudo != conteudo)
            _pendente = new Tentativa(conteudo, Guid.NewGuid().ToString());

        var tentativa = _pendente;
        var resultado = await api.RegistrarAsync(novo, tentativa.Chave);

        if ((resultado.Sucesso || resultado.Status == HttpStatusCode.UnprocessableEntity) && _pendente == tentativa)
            _pendente = null;

        return resultado;
    }

    private sealed record Tentativa((string, decimal?, DateOnly, string?) Conteudo, string Chave);
}
