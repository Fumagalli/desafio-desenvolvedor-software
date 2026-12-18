namespace Painel.Servicos;

public sealed class PainelDoDia(LancamentosApi lancamentosApi, ConsolidadoApi consolidadoApi, TimeProvider relogio)
{
    private static readonly TimeSpan Validade = TimeSpan.FromSeconds(5);

    private int _pedido;
    private long _pedidoEm;
    private long? _saldoEm;

    public DateOnly Dia { get; private set; }
    public SaldoDiario? Saldo { get; private set; }
    public IReadOnlyList<Lancamento>? Lancamentos { get; private set; }
    public IReadOnlyList<string> Avisos { get; private set; } = [];
    public bool Carregando { get; private set; }

    public bool Vencido => relogio.GetElapsedTime(_pedidoEm) >= Validade;

    public int? SegundosDesdeOSaldo =>
        _saldoEm is { } instante ? (int)relogio.GetElapsedTime(instante).TotalSeconds : null;

    public Task SelecionarAsync(DateOnly dia)
    {
        if (dia != Dia)
        {
            Dia = dia;
            Saldo = null;
            Lancamentos = null;
            Avisos = [];
            _saldoEm = null;
            Carregando = true;
        }

        return AtualizarAsync();
    }

    public async Task AtualizarAsync()
    {
        var pedido = ++_pedido;
        _pedidoEm = relogio.GetTimestamp();

        var lancamentos = lancamentosApi.ListarAsync(Dia);
        var saldo = consolidadoApi.ObterSaldoAsync(Dia);
        var resultadoLancamentos = await lancamentos;
        var resultadoSaldo = await saldo;

        if (pedido != _pedido)
            return;

        Carregando = false;
        List<string> avisos = [];

        if (resultadoLancamentos.Sucesso)
            Lancamentos = resultadoLancamentos.Valor;
        else
            avisos.Add(Lancamentos is null
                ? "Não foi possível carregar os lançamentos."
                : "Lista não atualizada; exibindo a última recebida.");

        if (resultadoSaldo.Sucesso)
        {
            Saldo = resultadoSaldo.Valor;
            _saldoEm = relogio.GetTimestamp();
        }
        else
        {
            avisos.Add(Saldo is null
                ? "Saldo indisponível no momento. O registro de lançamentos não depende dele."
                : "Saldo não atualizado; exibindo o último recebido.");
        }

        Avisos = avisos;
    }
}
