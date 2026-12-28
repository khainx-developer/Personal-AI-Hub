using Microsoft.Extensions.Options;

namespace PersonalAIHub.Application.Gateway;

internal sealed class HeuristicComplexityScorer(IOptions<ComplexityScorerOptions> options) : IComplexityScorer
{
    public double Score(AiRequestContext context)
    {
        var o = options.Value;
        var tokens = Clamp01((double)Math.Max(context.EstimatedTokens, 0) / o.TokenCeiling);
        var sources = Clamp01((double)Math.Max(context.SourceCount, 0) / o.SourceCeiling);
        var output = context.Output == OutputKind.OpenReasoning ? 1.0 : 0.0;
        // Low retrieval confidence needs a stronger model, so the signal is the inverse of confidence.
        var retrieval = context.RetrievalConfidence is { } c ? 1.0 - Clamp01(c) : 0.0;
        var flags = context.Flags != ComplexityFlags.None ? 1.0 : 0.0;
        var failures = context.RecentFailureRate is { } f ? Clamp01(f) : 0.0;

        var total = (tokens * o.TokenWeight) + (sources * o.SourceWeight) + (output * o.OutputWeight)
            + (retrieval * o.RetrievalWeight) + (flags * o.FlagWeight) + (failures * o.FailureWeight);
        return Clamp01(total);
    }

    private static double Clamp01(double v) => Math.Clamp(v, 0.0, 1.0);
}
