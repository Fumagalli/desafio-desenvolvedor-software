using FluxoCaixa.Contracts;
using Lancamentos.Domain;

namespace Lancamentos.Application.Tests;

public class RegistrarLancamentoHandlerTests
{
    private readonly Fake _fake = new();

    private RegistrarLancamentoHandler Handler => new(_fake, _fake, _fake, _fake, TimeProvider.System);

    [Fact]
    public async Task Grava_e_publica_antes_de_salvar()
    {
        var comando = new RegistrarLancamentoCommand(TipoLancamento.Debito, 5m, DateOnly.FromDateTime(DateTime.UtcNow), null, Origem: "painel");

        var lancamento = await Handler.ExecutarAsync(comando, CancellationToken.None);

        Assert.Equal(["adicionar", "publicar", "salvar"], _fake.Chamadas);
        Assert.Equal(lancamento.Id, _fake.Evento!.LancamentoId);
        Assert.Equal(TipoLancamento.Debito, _fake.Evento.Tipo);
        Assert.Equal(5m, _fake.Evento.Valor);
        Assert.Equal("painel", _fake.Evento.Origem);
    }

    [Fact]
    public async Task Lancamento_invalido_nao_grava_nem_publica()
    {
        var comando = new RegistrarLancamentoCommand(TipoLancamento.Credito, 0m, DateOnly.FromDateTime(DateTime.UtcNow), null);

        await Assert.ThrowsAsync<DomainException>(() => Handler.ExecutarAsync(comando, CancellationToken.None));

        Assert.Empty(_fake.Chamadas);
    }

    private sealed class Fake : ILancamentoRepository, IPublicadorEventos, IUnidadeDeTrabalho, IChavesIdempotencia
    {
        public List<string> Chamadas { get; } = [];
        public LancamentoRegistrado? Evento { get; private set; }

        public void Adicionar(Lancamento lancamento) => Chamadas.Add("adicionar");

        public Task<Lancamento?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<Lancamento?>(null);

        public Task<Lancamento?> ObterEstornoDeAsync(Guid original, CancellationToken cancellationToken) =>
            Task.FromResult<Lancamento?>(null);

        public Task<int> ContarPorDataAsync(DateOnly data, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Lancamento>> ListarPorDataAsync(DateOnly data, int pagina, int tamanho, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Lancamento>>([]);

        public Task PublicarAsync(LancamentoRegistrado evento, CancellationToken cancellationToken)
        {
            Chamadas.Add("publicar");
            Evento = evento;
            return Task.CompletedTask;
        }

        public Task SalvarAsync(CancellationToken cancellationToken)
        {
            Chamadas.Add("salvar");
            return Task.CompletedTask;
        }

        public Task<TotaisDoDia> TotalizarAsync(DateOnly data, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ChaveIdempotencia?> ObterAsync(string chave, CancellationToken cancellationToken) =>
            Task.FromResult<ChaveIdempotencia?>(null);

        public void Adicionar(ChaveIdempotencia chave) => Chamadas.Add("chave");
    }
}
