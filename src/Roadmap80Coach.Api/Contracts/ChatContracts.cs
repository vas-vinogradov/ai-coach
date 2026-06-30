namespace Roadmap80Coach.Api.Contracts;

public sealed record ChatMessageRequest(Guid UserId, string Message);

public sealed record ChatHistoryMessageResponse(
    Guid Id,
    string Role,
    string Content,
    DateTimeOffset CreatedAtUtc);

public sealed record ProposalResponse(
    Guid ProposalId,
    string ToolName,
    string PayloadJson,
    decimal? Confidence,
    string Status);

public sealed record ChatMessageResponse(
    string AssistantMessage,
    ProposalResponse? Proposal);
