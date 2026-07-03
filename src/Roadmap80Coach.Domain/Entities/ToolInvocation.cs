namespace Roadmap80Coach.Domain.Entities;

public sealed class ToolInvocation
{
    public Guid Id { get; set; }
    public Guid? ReasoningSessionId { get; set; }
    public Guid? DraftProposalId { get; set; }
    public Guid? CommandProposalId { get; set; }
    public Guid? RawInputId { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string ToolVersion { get; set; } = string.Empty;
    public string Capability { get; set; } = string.Empty;
    public int Sequence { get; set; }
    public string Actor { get; set; } = "csharp_orchestrator";
    public string InputJson { get; set; } = "{}";
    public string InputSummary { get; set; } = string.Empty;
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string Status { get; set; } = "queued";
    public long? DurationMs { get; set; }
    public string? DiagnosticsJson { get; set; }
    public string? Error { get; set; }
}
