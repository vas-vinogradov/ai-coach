namespace Roadmap80Coach.Domain.Entities;

public sealed class CommandProposal
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? RawInputId { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public string? CanonicalProposalJson { get; set; }
    public decimal? Confidence { get; set; }
    public string PlannerSource { get; set; } = "rule_based";
    public CommandProposalStatus Status { get; set; }
    public DateTimeOffset ProposedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
}
