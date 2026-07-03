namespace Roadmap80Coach.Api.Application.Conversation;

public sealed class RuleBasedConversationPlanner : IConversationPlanner
{
    private readonly IIntentClassifier _intentClassifier;
    private readonly IIntentRouter _intentRouter;

    public RuleBasedConversationPlanner(
        IIntentClassifier intentClassifier,
        IIntentRouter intentRouter)
    {
        _intentClassifier = intentClassifier;
        _intentRouter = intentRouter;
    }

    public ConversationPlan Plan(string message, DateTimeOffset nowUtc)
    {
        var intent = _intentClassifier.Classify(message);
        var extractors = _intentRouter.Route(intent);
        var plannedCommands = new List<PlannedCommand>();

        foreach (var extractor in extractors)
        {
            var extraction = extractor.TryExtract(message, nowUtc);
            if (extraction is null)
            {
                continue;
            }

            plannedCommands.Add(new PlannedCommand(
                extraction.ToolName,
                extraction.PayloadJson,
                extraction.Confidence,
                extraction.Explanation,
                "rule_based"));

            break;
        }

        if (plannedCommands.Count > 0)
        {
            return new ConversationPlan(
                ConversationResponseType.ProposeCommands,
                plannedCommands,
                Array.Empty<string>(),
                plannedCommands.Max(x => x.Confidence),
                "Planned one command from rule-based extraction.");
        }

        return new ConversationPlan(
            ConversationResponseType.Unsupported,
            Array.Empty<PlannedCommand>(),
            Array.Empty<string>(),
            intent.Confidence,
            intent.Explanation);
    }
}
