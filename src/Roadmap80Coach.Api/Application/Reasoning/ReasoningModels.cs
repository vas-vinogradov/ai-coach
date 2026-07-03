using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Domain.Entities;

namespace Roadmap80Coach.Api.Application.Reasoning;

public sealed class WorkingMemory
{
    public WorkingMemory(RawInput evidence, DraftProposal draft)
    {
        Evidence = evidence;
        CurrentDraft = draft;
    }

    public RawInput Evidence { get; }
    public DraftProposal CurrentDraft { get; }
    public ResolvedRunContext? ResolvedContext { get; set; }
    public List<ReasoningTraceEvent> Trace { get; } = new();
    public int IterationCount { get; set; }
}

public sealed record ResolvedRunContext(
    string Reference,
    Guid? RunLogId,
    DateTimeOffset? OccurredAtUtc,
    string Status,
    decimal Confidence,
    IReadOnlyList<Guid> CandidateIds);

public sealed record CompletionDiagnostics(
    IReadOnlyList<string> CompletedFields,
    IReadOnlyList<string> MissingFields,
    IReadOnlyList<string> ConflictingFields,
    IReadOnlyList<string> SafeToSaveWarnings,
    IReadOnlyList<string> UnsafeToSaveReasons);

public sealed record ValidationResult(
    string Outcome,
    bool CanPropose,
    bool CanSaveAnyway,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

public sealed record ReasoningTraceEvent(
    int Iteration,
    string Goal,
    string? CapabilityInvoked,
    string InputSummary,
    string OutputSummary,
    string Status,
    decimal? Confidence,
    long DurationMs,
    IReadOnlyList<string> Diagnostics);

public sealed record ReasoningEngineResult(
    bool Handled,
    string? AssistantMessage,
    ProposalResponse? Proposal);
