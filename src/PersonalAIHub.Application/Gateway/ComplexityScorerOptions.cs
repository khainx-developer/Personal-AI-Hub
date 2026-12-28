using Microsoft.Extensions.Options;

namespace PersonalAIHub.Application.Gateway;

public sealed class ComplexityScorerOptions
{
    public const string SectionName = "Gateway:Complexity";

    public double LowThreshold { get; set; } = 0.30;
    public double HighThreshold { get; set; } = 0.65;

    public int TokenCeiling { get; set; } = 8000;
    public int SourceCeiling { get; set; } = 5;

    public double TokenWeight { get; set; } = 0.25;
    public double SourceWeight { get; set; } = 0.20;
    public double OutputWeight { get; set; } = 0.20;
    public double RetrievalWeight { get; set; } = 0.15;
    public double FlagWeight { get; set; } = 0.10;
    public double FailureWeight { get; set; } = 0.10;
}

internal sealed class ComplexityScorerOptionsValidator : IValidateOptions<ComplexityScorerOptions>
{
    public ValidateOptionsResult Validate(string? name, ComplexityScorerOptions o)
    {
        var errors = new List<string>();
        if (o.LowThreshold is <= 0 or >= 1 || o.HighThreshold is <= 0 or >= 1)
        {
            errors.Add("Thresholds must be greater than 0 and less than 1.");
        }

        if (o.LowThreshold >= o.HighThreshold)
        {
            errors.Add("LowThreshold must be less than HighThreshold.");
        }

        if (o.TokenCeiling <= 0 || o.SourceCeiling <= 0)
        {
            errors.Add("TokenCeiling and SourceCeiling must be greater than 0.");
        }

        double[] weights = [o.TokenWeight, o.SourceWeight, o.OutputWeight, o.RetrievalWeight, o.FlagWeight, o.FailureWeight];
        if (weights.Any(w => w < 0))
        {
            errors.Add("Weights must not be negative.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
