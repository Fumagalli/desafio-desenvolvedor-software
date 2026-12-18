using FluxoCaixa.Contracts;
using Lancamentos.Domain;

namespace Lancamentos.Application;

public sealed record RegistrarLancamentoCommand(TipoLancamento Tipo, decimal Valor, DateOnly Data, string? Descricao);

public sealed class RegistrarLancamentoHandler(
    ILancamentoRepository repositorio,
    IPublicadorEventos publicador,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    TimeProvider relogio)
{
    public async Task<Lancamento> ExecutarAsync(RegistrarLancamentoCommand comando, CancellationToken cancellationToken)
    {
        var lancamento = Lancamento.Registrar(comando.Tipo, comando.Valor, comando.Data, comando.Descricao, relogio.GetUtcNow());

        repositorio.Adicionar(lancamento);
        await publicador.PublicarAsync(
            new LancamentoRegistrado(lancamento.Id, lancamento.Data, lancamento.Tipo.ToString(), lancamento.Valor, lancamento.CriadoEm),
            cancellationToken);
        await unidadeDeTrabalho.SalvarAsync(cancellationToken);

        return lancamento;
    }
}
