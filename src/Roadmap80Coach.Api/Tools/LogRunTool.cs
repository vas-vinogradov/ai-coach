using System.Text.Json;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Domain.Tools;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Tools;

public sealed class LogRunTool : IDomainTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Name => ToolNames.LogRun;

    public Task<ToolCommitResult> CommitAsync(CommandProposal proposal, CoachDbContext db, CancellationToken cancellationToken)
    {
        if (proposal.Status != CommandProposalStatus.Proposed)
        {
            return Task.FromResult(new ToolCommitResult(false, "Proposal is not in proposed state."));
        }

        LogRunPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<LogRunPayload>(proposal.PayloadJson, JsonOptions);
        }
        catch (JsonException)
        {
            return Task.FromResult(new ToolCommitResult(false, "Invalid proposal payload."));
        }

        if (payload is null)
        {
            return Task.FromResult(new ToolCommitResult(false, "Missing proposal payload."));
        }

        if (payload.DistanceM is <= 0 or > 200000)
        {
            return Task.FromResult(new ToolCommitResult(false, "DistanceM is outside allowed range."));
        }

        if (payload.DurationS is <= 0 or > 172800)
        {
            return Task.FromResult(new ToolCommitResult(false, "DurationS is outside allowed range."));
        }

        if (payload.EnteredDistance <= 0)
        {
            return Task.FromResult(new ToolCommitResult(false, "Entered distance must be positive."));
        }

        if (payload.EnteredDistanceUnit is not ("mi" or "km" or "m"))
        {
            return Task.FromResult(new ToolCommitResult(false, "Entered distance unit must be mi, km, or m."));
        }

        if (string.IsNullOrWhiteSpace(payload.Source))
        {
            return Task.FromResult(new ToolCommitResult(false, "Source is required."));
        }

        if (string.IsNullOrWhiteSpace(payload.InferredFrom))
        {
            return Task.FromResult(new ToolCommitResult(false, "InferredFrom is required."));
        }

        if (payload.Confidence is < 0m or > 1m)
        {
            return Task.FromResult(new ToolCommitResult(false, "Confidence must be between 0 and 1 when provided."));
        }

        if (!IsPlausibleHeartRate(payload.AvgHr))
        {
            return Task.FromResult(new ToolCommitResult(false, "AvgHr is outside plausible range."));
        }

        if (!IsPlausibleHeartRate(payload.MaxHr))
        {
            return Task.FromResult(new ToolCommitResult(false, "MaxHr is outside plausible range."));
        }

        if (payload.Rpe is < 1 or > 10)
        {
            return Task.FromResult(new ToolCommitResult(false, "RPE must be between 1 and 10 when provided."));
        }

        db.RunLogs.Add(new RunLog
        {
            Id = Guid.NewGuid(),
            UserId = proposal.UserId,
            DistanceM = payload.DistanceM,
            DurationS = payload.DurationS,
            EnteredDistance = payload.EnteredDistance,
            EnteredDistanceUnit = payload.EnteredDistanceUnit,
            EnteredDuration = payload.EnteredDuration,
            StartedAtUtc = payload.StartedAtUtc,
            AvgHr = payload.AvgHr,
            MaxHr = payload.MaxHr,
            Rpe = payload.Rpe,
            Notes = payload.Notes,
            Source = payload.Source,
            Origin = OriginResolver.ForProposal(proposal, db),
            InferredFrom = payload.InferredFrom,
            Confidence = payload.Confidence,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        proposal.Status = CommandProposalStatus.Committed;
        proposal.DecidedAtUtc = DateTimeOffset.UtcNow;

        return Task.FromResult(new ToolCommitResult(true, "Run entry committed."));
    }

    private static bool IsPlausibleHeartRate(int? value)
    {
        return value is null or >= 30 and <= 240;
    }
}
