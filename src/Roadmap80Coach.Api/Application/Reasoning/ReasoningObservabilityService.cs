using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Application.Reasoning;

public interface IReasoningObservability
{
    ReasoningSession? CurrentSession { get; }
    ReasoningSession StartSession(Guid userId, RawInput rawInput, DateTimeOffset nowUtc);
    void RecordEvent(ReasoningTraceEventInput input);
    void CompleteSession(string status, Guid? commandProposalId = null, string? diagnosticsJson = null);
    Task MarkProposalDecisionAsync(Guid proposalId, string decision, CancellationToken cancellationToken);
}

public sealed record ReasoningTraceEventInput(
    string Stage,
    string Capability,
    string InputSummary,
    string OutputSummary,
    string Status,
    long? DurationMs = null,
    string? DiagnosticsJson = null,
    string? AiModel = null,
    int? InputTokens = null,
    int? OutputTokens = null,
    int? TotalTokens = null,
    long? LatencyMs = null,
    decimal? Confidence = null,
    string? Error = null);

public sealed class ReasoningObservabilityService : IReasoningObservability
{
    private readonly CoachDbContext _db;
    private int _sequence;

    public ReasoningObservabilityService(CoachDbContext db)
    {
        _db = db;
    }

    public ReasoningSession? CurrentSession { get; private set; }

    public ReasoningSession StartSession(Guid userId, RawInput rawInput, DateTimeOffset nowUtc)
    {
        var session = new ReasoningSession
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RawInputId = rawInput.Id,
            StartedAtUtc = nowUtc,
            Status = "started",
            EvidenceSummary = Summarize(rawInput.RawMessage, 1000)
        };

        CurrentSession = session;
        _sequence = 0;
        _db.ReasoningSessions.Add(session);
        return session;
    }

    public void RecordEvent(ReasoningTraceEventInput input)
    {
        if (CurrentSession is null)
        {
            return;
        }

        _sequence++;
        _db.ReasoningTraceEvents.Add(new Roadmap80Coach.Domain.Entities.ReasoningTraceEvent
        {
            Id = Guid.NewGuid(),
            ReasoningSessionId = CurrentSession.Id,
            Sequence = _sequence,
            TimestampUtc = DateTimeOffset.UtcNow,
            Stage = input.Stage,
            Capability = input.Capability,
            DurationMs = input.DurationMs,
            InputSummary = Summarize(input.InputSummary, 2000),
            OutputSummary = Summarize(input.OutputSummary, 2000),
            Status = input.Status,
            DiagnosticsJson = input.DiagnosticsJson,
            AiModel = input.AiModel,
            InputTokens = input.InputTokens,
            OutputTokens = input.OutputTokens,
            TotalTokens = input.TotalTokens,
            LatencyMs = input.LatencyMs,
            Confidence = input.Confidence,
            Error = input.Error
        });

        if (input.AiModel is not null)
        {
            CurrentSession.AiLatencyMs = (CurrentSession.AiLatencyMs ?? 0) + (input.LatencyMs ?? input.DurationMs ?? 0);
        }

        if (input.Stage.Contains("Context", StringComparison.OrdinalIgnoreCase)
            || input.Capability.Contains("context", StringComparison.OrdinalIgnoreCase))
        {
            CurrentSession.ContextResolutionLatencyMs = (CurrentSession.ContextResolutionLatencyMs ?? 0) + (input.DurationMs ?? 0);
        }

        if (input.Status.Equals("clarify", StringComparison.OrdinalIgnoreCase)
            || input.Status.Equals("clarifying", StringComparison.OrdinalIgnoreCase))
        {
            CurrentSession.ClarificationCount++;
        }

        if (!string.IsNullOrWhiteSpace(input.Error)
            || input.Status.Equals("failed", StringComparison.OrdinalIgnoreCase))
        {
            if (input.AiModel is not null
                || input.Capability.Contains("openai", StringComparison.OrdinalIgnoreCase))
            {
                CurrentSession.AiFailureCount++;
            }

            if (input.Stage.Contains("Validation", StringComparison.OrdinalIgnoreCase)
                || input.Capability.Contains("validate", StringComparison.OrdinalIgnoreCase))
            {
                CurrentSession.ValidationFailureCount++;
            }
        }
    }

    public void CompleteSession(string status, Guid? commandProposalId = null, string? diagnosticsJson = null)
    {
        if (CurrentSession is null)
        {
            return;
        }

        var completedAt = DateTimeOffset.UtcNow;
        CurrentSession.CompletedAtUtc = completedAt;
        CurrentSession.Status = status;
        CurrentSession.CommandProposalId = commandProposalId ?? CurrentSession.CommandProposalId;
        CurrentSession.TotalDurationMs = (long)(completedAt - CurrentSession.StartedAtUtc).TotalMilliseconds;
        CurrentSession.DiagnosticsJson = diagnosticsJson;
    }

    public async Task MarkProposalDecisionAsync(Guid proposalId, string decision, CancellationToken cancellationToken)
    {
        var session = await _db.ReasoningSessions
            .Where(x => x.CommandProposalId == proposalId)
            .OrderByDescending(x => x.StartedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (session is null)
        {
            return;
        }

        session.ProposalDecision = decision;
        session.Status = decision;
        _db.ReasoningTraceEvents.Add(new Roadmap80Coach.Domain.Entities.ReasoningTraceEvent
        {
            Id = Guid.NewGuid(),
            ReasoningSessionId = session.Id,
            Sequence = await _db.ReasoningTraceEvents.CountAsync(x => x.ReasoningSessionId == session.Id, cancellationToken) + 1,
            TimestampUtc = DateTimeOffset.UtcNow,
            Stage = "Commit",
            Capability = $"proposal.{decision}",
            InputSummary = proposalId.ToString(),
            OutputSummary = $"Proposal {decision}.",
            Status = decision
        });
    }

    private static string Summarize(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}

public sealed class ReasoningQueryService
{
    private readonly CoachDbContext _db;

    public ReasoningQueryService(CoachDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<ReasoningSessionSummaryResponse>> GetRecentSessionsAsync(int limit, CancellationToken cancellationToken)
    {
        var normalizedLimit = Math.Clamp(limit, 1, 100);
        return await _db.ReasoningSessions
            .AsNoTracking()
            .OrderByDescending(x => x.StartedAtUtc)
            .Take(normalizedLimit)
            .Select(x => new ReasoningSessionSummaryResponse(
                x.Id,
                x.UserId,
                x.RawInputId,
                x.CommandProposalId,
                x.StartedAtUtc,
                x.CompletedAtUtc,
                x.Status,
                x.EvidenceSummary,
                x.TotalDurationMs,
                x.AiLatencyMs,
                x.ContextResolutionLatencyMs,
                x.ClarificationCount,
                x.ProposalDecision,
                x.AiFailureCount,
                x.ValidationFailureCount))
            .ToListAsync(cancellationToken);
    }

    public async Task<ReasoningSessionResponse?> GetSessionAsync(Guid id, CancellationToken cancellationToken)
    {
        var session = await _db.ReasoningSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (session is null)
        {
            return null;
        }

        var events = await _db.ReasoningTraceEvents
            .AsNoTracking()
            .Where(x => x.ReasoningSessionId == id)
            .OrderBy(x => x.Sequence)
            .Select(x => new ReasoningTraceEventResponse(
                x.Id,
                x.Sequence,
                x.TimestampUtc,
                x.Stage,
                x.Capability,
                x.DurationMs,
                x.InputSummary,
                x.OutputSummary,
                x.Status,
                x.DiagnosticsJson,
                x.AiModel,
                x.InputTokens,
                x.OutputTokens,
                x.TotalTokens,
                x.LatencyMs,
                x.Confidence,
                x.Error))
            .ToListAsync(cancellationToken);

        return new ReasoningSessionResponse(
            session.Id,
            session.UserId,
            session.RawInputId,
            session.CommandProposalId,
            session.StartedAtUtc,
            session.CompletedAtUtc,
            session.Status,
            session.EvidenceSummary,
            session.TotalDurationMs,
            session.AiLatencyMs,
            session.ContextResolutionLatencyMs,
            session.ClarificationCount,
            session.ProposalDecision,
            session.AiFailureCount,
            session.ValidationFailureCount,
            session.DiagnosticsJson,
            events);
    }
}
