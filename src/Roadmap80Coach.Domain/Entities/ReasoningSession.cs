namespace Roadmap80Coach.Domain.Entities;

public sealed class ReasoningSession
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? RawInputId { get; set; }
    public Guid? CommandProposalId { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string Status { get; set; } = "started";
    public string EvidenceSummary { get; set; } = string.Empty;
    public long? TotalDurationMs { get; set; }
    public long? AiLatencyMs { get; set; }
    public long? ContextResolutionLatencyMs { get; set; }
    public int ClarificationCount { get; set; }
    public string? ProposalDecision { get; set; }
    public int AiFailureCount { get; set; }
    public int ValidationFailureCount { get; set; }
    public string? DiagnosticsJson { get; set; }
}
