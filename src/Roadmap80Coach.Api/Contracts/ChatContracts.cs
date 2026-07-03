namespace Roadmap80Coach.Api.Contracts;

public sealed record ChatMessageRequest(Guid UserId, string Message, string? Origin = null);

public sealed record ChatHistoryMessageResponse(
    Guid Id,
    string Role,
    string Content,
    DateTimeOffset CreatedAtUtc);

public sealed record ProposalResponse(
    Guid ProposalId,
    string ToolName,
    string PayloadJson,
    string? CanonicalProposalJson,
    decimal? Confidence,
    string PlannerSource,
    string Status,
    DateTimeOffset CreatedAt,
    Guid? RawInputId);

public sealed record AiDiagnosticsResponse(
    bool AiAvailable,
    bool AiRequestSent,
    bool AiResponseReceived,
    bool FallbackUsed,
    string? FailureReason);

public sealed record ChatMessageResponse(
    string AssistantMessage,
    ProposalResponse? Proposal,
    AiDiagnosticsResponse? Diagnostics = null);
