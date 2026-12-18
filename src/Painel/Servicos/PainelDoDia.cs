namespace Painel.Servicos;

public sealed class PainelDoDia(LancamentosApi lancamentosApi, ConsolidadoApi consolidadoApi, TimeProvider relogio)
{
    private static readonly TimeSpan Validade = TimeSpan.FromSeconds(5);

    private int _pedido;
    private int _paginaPedida = 1;
    private long _pedidoEm;
    private long? _saldoEm;

    public DateOnly Dia { get; private set; }
    public SaldoDiario? Saldo { get; private set; }
    public IReadOnlyList<Lancamento>? Lancamentos { get; private set; }
    public IReadOnlyList<string> Avisos { get; private set; } = [];
    public bool Carregando { get; private set; }
    public int Pagina { get; private set; } = 1;
    public int Total { get; private set; }

    public bool Paginado => Total > PaginaDeLancamentos.Tamanho;
    public bool TemAnterior => Pagina > 1;
    public bool TemProxima => Pagina < UltimaPagina(Total);

    public string ResumoDaPagina
    {
        get
        {
            if (!Paginado || Lancamentos is not { Count: > 0 } itens)
                return string.Empty;

            var inicio = (Pagina - 1) * PaginaDeLancamentos.Tamanho + 1;
            return $"Mostrando {inicio}–{inicio + itens.Count - 1} de {Total}";
        }
    }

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
            _paginaPedida = Pagina = 1;
            Total = 0;
        }

        return AtualizarAsync();
    }

    public Task IrParaAsync(int pagina)
    {
        _paginaPedida = Math.Clamp(pagina, 1, UltimaPagina(Total));
        return AtualizarAsync();
    }

    public async Task AtualizarAsync()
    {
        var pedido = ++_pedido;
        _pedidoEm = relogio.GetTimestamp();

        var pagina = _paginaPedida;
        var lancamentos = lancamentosApi.ListarAsync(Dia, pagina);
        var saldo = consolidadoApi.ObterSaldoAsync(Dia);
        var resultadoLancamentos = await lancamentos;
        var resultadoSaldo = await saldo;

        if (pedido != _pedido)
            return;

        if (resultadoLancamentos.Valor is { } recebida && pagina > UltimaPagina(recebida.Total))
        {
            _paginaPedida = UltimaPagina(recebida.Total);
            await AtualizarAsync();
            return;
        }

        Carregando = false;
        List<string> avisos = [];

        if (resultadoLancamentos.Valor is { } atual)
        {
            Lancamentos = atual.Itens;
            Total = atual.Total;
            Pagina = pagina;
        }
        else
        {
            _paginaPedida = Pagina;
            avisos.Add(Lancamentos is null
                ? "Não foi possível carregar os lançamentos."
                : "Lista não atualizada; exibindo a última recebida.");
        }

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

    private static int UltimaPagina(int total) =>
        Math.Max(1, (total + PaginaDeLancamentos.Tamanho - 1) / PaginaDeLancamentos.Tamanho);
}
