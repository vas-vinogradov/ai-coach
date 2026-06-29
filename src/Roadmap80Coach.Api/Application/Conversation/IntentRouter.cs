namespace Roadmap80Coach.Api.Application.Conversation;

public sealed class IntentRouter : IIntentRouter
{
    private readonly IReadOnlyList<ICommandExtractor> _extractors;

    public IntentRouter(IEnumerable<ICommandExtractor> extractors)
    {
        _extractors = extractors.ToArray();
    }

    public IReadOnlyList<ICommandExtractor> Route(IntentResult intentResult)
    {
        if (intentResult.IntentType != IntentType.LogEntry)
        {
            return Array.Empty<ICommandExtractor>();
        }

        return _extractors;
    }
}
