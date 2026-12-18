namespace Painel.Servicos;

public sealed record EventoAutoscaler(DateTimeOffset Em, string Mensagem);

public sealed record StatusAutoscaler(
    int Replicas,
    int ReplicasMin,
    int ReplicasMax,
    int RpsPorReplica,
    int FilaLimite,
    double RequisicoesPorSegundo,
    int MensagensNaFila,
    string? UltimaDecisao,
    DateTimeOffset AtualizadoEm,
    IReadOnlyList<EventoAutoscaler>? Eventos)
{
    private const int EventosExibidos = 10;
    private const int SegundosDeTolerancia = 15;

    public bool CargaAlta =>
        (RpsPorReplica > 0 && RequisicoesPorSegundo > RpsPorReplica * Replicas) ||
        (FilaLimite > 0 && MensagensNaFila > FilaLimite);

    public IEnumerable<EventoAutoscaler> EventosRecentes =>
        (Eventos ?? []).OrderByDescending(evento => evento.Em).Take(EventosExibidos);

    public int? SegundosParado(DateTimeOffset agora)
    {
        var atraso = (int)(agora - AtualizadoEm).TotalSeconds;
        return atraso > SegundosDeTolerancia ? atraso : null;
    }
}
