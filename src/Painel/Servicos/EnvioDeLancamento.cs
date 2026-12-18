using System.Net;

namespace Painel.Servicos;

public sealed class EnvioDeLancamento(LancamentosApi api)
{
    private const decimal ValorMaximo = 1_000_000.00m;

    private Tentativa? _pendente;

    public async Task<Resultado<Lancamento>> EnviarAsync(NovoLancamento novo)
    {
        if (novo.Valor > ValorMaximo)
            return Resultado<Lancamento>.Falha("O valor máximo por lançamento é R$ 1.000.000,00.");

        var data = novo.Data;
        var conteudo = (novo.Tipo, novo.Valor, data, novo.Descricao);

        if (_pendente is null || _pendente.Conteudo != conteudo)
            _pendente = new Tentativa(conteudo, Guid.NewGuid().ToString());

        var tentativa = _pendente;
        var resultado = await api.RegistrarAsync(novo, tentativa.Chave);

        if ((resultado.Sucesso || resultado.Status == HttpStatusCode.UnprocessableEntity) && _pendente == tentativa)
            _pendente = null;

        if (!resultado.Sucesso && resultado.Status is null or >= HttpStatusCode.InternalServerError)
            novo.FixarData(data);

        return resultado;
    }

    private sealed record Tentativa((string, decimal?, DateOnly, string?) Conteudo, string Chave);
}
