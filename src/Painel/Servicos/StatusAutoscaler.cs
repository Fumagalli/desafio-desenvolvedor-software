namespace Painel.Servicos;

public sealed record EventoAutoscaler(DateTimeOffset Em, string Mensagem);

public sealed record StatusAutoscaler(
    int Replicas,
    int ReplicasMin,
    int ReplicasMax,
    double RequisicoesPorSegundo,
    int MensagensNaFila,
    string? UltimaDecisao,
    DateTimeOffset AtualizadoEm,
    IReadOnlyList<EventoAutoscaler>? Eventos)
{
    private const int RequisicoesPorReplica = 150;
    private const int LimiteDaFila = 100;
    private const int EventosExibidos = 10;

    public bool CargaAlta =>
        RequisicoesPorSegundo > RequisicoesPorReplica * Replicas || MensagensNaFila > LimiteDaFila;

    public IEnumerable<EventoAutoscaler> EventosRecentes =>
        (Eventos ?? []).OrderByDescending(evento => evento.Em).Take(EventosExibidos);
}
