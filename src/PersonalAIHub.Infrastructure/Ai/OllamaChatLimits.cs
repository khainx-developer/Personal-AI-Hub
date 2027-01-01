using Microsoft.Extensions.Options;
using PersonalAIHub.Application.Ai;

namespace PersonalAIHub.Infrastructure.Ai;

internal sealed class OllamaChatLimits(IOptions<OllamaChatOptions> options) : IChatLimits
{
    public int MaxPromptChars => options.Value.MaxPromptChars;

    public int MaxOutputChars => options.Value.MaxOutputChars;
}
