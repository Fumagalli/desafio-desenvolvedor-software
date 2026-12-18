using System.Diagnostics;
using OpenTelemetry;

namespace Lancamentos.Api;

internal sealed class DescartaSqlSemPai : BaseProcessor<Activity>
{
    public override void OnEnd(Activity data)
    {
        if (data.Source.Name == "Npgsql" && data.ParentSpanId == default)
            data.ActivityTraceFlags &= ~ActivityTraceFlags.Recorded;
    }
}
