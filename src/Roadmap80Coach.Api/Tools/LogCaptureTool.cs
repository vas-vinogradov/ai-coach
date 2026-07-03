using System.Text.Json;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Domain.Tools;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Tools;

public sealed class LogCaptureTool : IDomainTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "sleep",
        "nap",
        "symptom",
        "note",
        "water",
        "supplement",
        "mood"
    };

    public string Name => ToolNames.LogCapture;

    public Task<ToolCommitResult> CommitAsync(CommandProposal proposal, CoachDbContext db, CancellationToken cancellationToken)
    {
        if (proposal.Status != CommandProposalStatus.Proposed)
        {
            return Task.FromResult(new ToolCommitResult(false, "Proposal is not in proposed state."));
        }

        LogCapturePayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<LogCapturePayload>(proposal.PayloadJson, JsonOptions);
        }
        catch (JsonException)
        {
            return Task.FromResult(new ToolCommitResult(false, "Invalid proposal payload."));
        }

        if (payload is null)
        {
            return Task.FromResult(new ToolCommitResult(false, "Missing proposal payload."));
        }

        var entryType = payload.EntryType.Trim().ToLowerInvariant();
        if (!AllowedTypes.Contains(entryType))
        {
            return Task.FromResult(new ToolCommitResult(false, "Unsupported capture entry type."));
        }

        if (string.IsNullOrWhiteSpace(payload.Title))
        {
            return Task.FromResult(new ToolCommitResult(false, "Title is required."));
        }

        if (payload.Amount is < 0m or > 100000m)
        {
            return Task.FromResult(new ToolCommitResult(false, "Amount is outside allowed range."));
        }

        db.CaptureLogs.Add(new CaptureLog
        {
            Id = Guid.NewGuid(),
            UserId = proposal.UserId,
            EntryType = entryType,
            OccurredAtUtc = payload.OccurredAtUtc,
            Title = payload.Title.Trim(),
            Details = payload.Details.Trim(),
            Amount = payload.Amount,
            Unit = string.IsNullOrWhiteSpace(payload.Unit) ? null : payload.Unit.Trim(),
            Source = string.IsNullOrWhiteSpace(payload.Source) ? "chat" : payload.Source.Trim(),
            Origin = OriginResolver.ForProposal(proposal, db),
            InferredFrom = string.IsNullOrWhiteSpace(payload.InferredFrom) ? "rule_based_text" : payload.InferredFrom.Trim(),
            Confidence = payload.Confidence,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        proposal.Status = CommandProposalStatus.Committed;
        proposal.DecidedAtUtc = DateTimeOffset.UtcNow;

        return Task.FromResult(new ToolCommitResult(true, $"{payload.Title.Trim()} entry committed."));
    }
}
