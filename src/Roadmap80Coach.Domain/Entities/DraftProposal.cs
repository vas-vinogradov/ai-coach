namespace Roadmap80Coach.Domain.Entities;

public sealed class DraftProposal
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? RawInputId { get; set; }
    public Guid? CommandProposalId { get; set; }
    public string Capability { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string Status { get; set; } = "collecting";
    public string StructuredFieldsJson { get; set; } = "{}";
    public string? Narrative { get; set; }
    public string? ResolvedContextJson { get; set; }
    public string? CompletionDiagnosticsJson { get; set; }
    public string? ValidationResultJson { get; set; }
    public string ReasoningTraceJson { get; set; } = "[]";
    public int IterationCount { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
