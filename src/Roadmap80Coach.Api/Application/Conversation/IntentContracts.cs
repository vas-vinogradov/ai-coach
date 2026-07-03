namespace Roadmap80Coach.Api.Application.Conversation;

public enum IntentType
{
    LogEntry = 0,
    Query = 1,
    Coach = 2,
    Memory = 3,
    Plan = 4,
    System = 5,
    Unknown = 6
}

public sealed record IntentResult(
    IntentType IntentType,
    decimal Confidence,
    string? Explanation);

public interface IIntentClassifier
{
    IntentResult Classify(string message);
}

public sealed record CommandExtraction(
    string ToolName,
    string PayloadJson,
    decimal Confidence,
    string? Explanation);

public enum ConversationResponseType
{
    Unsupported = 0,
    ProposeCommands = 1,
    Clarify = 2
}

public sealed record PlannedCommand(
    string ToolName,
    string PayloadJson,
    decimal Confidence,
    string? Explanation,
    string Source = "ai_assisted",
    string? CanonicalProposalJson = null);

public sealed record AiPlanningDiagnostics(
    bool AiAvailable,
    bool AiRequestSent,
    bool AiResponseReceived,
    bool FallbackUsed,
    string? FailureReason);

public sealed record ConversationPlan(
    ConversationResponseType ResponseType,
    IReadOnlyList<PlannedCommand> PlannedCommands,
    IReadOnlyList<string> ClarificationQuestions,
    decimal Confidence,
    string? Explanation,
    AiPlanningDiagnostics? Diagnostics = null);

public interface ICommandExtractor
{
    string ToolName { get; }
    CommandExtraction? TryExtract(string message, DateTimeOffset nowUtc);
}

public interface IIntentRouter
{
    IReadOnlyList<ICommandExtractor> Route(IntentResult intentResult);
}

public interface IConversationPlanner
{
    ConversationPlan Plan(string message, DateTimeOffset nowUtc);
}

public interface IAiConversationPlanner
{
    Task<ConversationPlan> PlanAsync(string message, DateTimeOffset nowUtc, CancellationToken cancellationToken);
}
