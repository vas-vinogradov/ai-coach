using System.Text.Json;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Domain.Tools;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Tools;

public sealed class LogFrictionTool : IDomainTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "friction",
        "bug",
        "idea"
    };
    private static readonly HashSet<string> AllowedSeverities = new(StringComparer.OrdinalIgnoreCase)
    {
        "low",
        "medium",
        "high"
    };

    public string Name => ToolNames.LogFriction;

    public Task<ToolCommitResult> CommitAsync(CommandProposal proposal, CoachDbContext db, CancellationToken cancellationToken)
    {
        if (proposal.Status != CommandProposalStatus.Proposed)
        {
            return Task.FromResult(new ToolCommitResult(false, "Proposal is not in proposed state."));
        }

        LogFrictionPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<LogFrictionPayload>(proposal.PayloadJson, JsonOptions);
        }
        catch (JsonException)
        {
            return Task.FromResult(new ToolCommitResult(false, "Invalid proposal payload."));
        }

        if (payload is null)
        {
            return Task.FromResult(new ToolCommitResult(false, "Missing proposal payload."));
        }

        var type = payload.Type.Trim().ToLowerInvariant();
        if (!AllowedTypes.Contains(type))
        {
            return Task.FromResult(new ToolCommitResult(false, "Unsupported friction type."));
        }

        if (string.IsNullOrWhiteSpace(payload.Description))
        {
            return Task.FromResult(new ToolCommitResult(false, "Description is required."));
        }

        var severity = string.IsNullOrWhiteSpace(payload.Severity) ? "medium" : payload.Severity.Trim().ToLowerInvariant();
        if (!AllowedSeverities.Contains(severity))
        {
            severity = "medium";
        }

        db.FrictionLogs.Add(new FrictionLog
        {
            Id = Guid.NewGuid(),
            UserId = proposal.UserId,
            Type = type,
            Title = string.IsNullOrWhiteSpace(payload.Title) ? BuildTitle(type, payload.Description) : payload.Title.Trim(),
            Description = payload.Description.Trim(),
            Area = string.IsNullOrWhiteSpace(payload.Area) ? "general" : payload.Area.Trim().ToLowerInvariant(),
            Severity = severity,
            Status = "open",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        proposal.Status = CommandProposalStatus.Committed;
        proposal.DecidedAtUtc = DateTimeOffset.UtcNow;

        return Task.FromResult(new ToolCommitResult(true, $"{type} logged."));
    }

    private static string BuildTitle(string type, string description)
    {
        var trimmed = description.Trim();
        var title = trimmed.Length <= 80 ? trimmed : trimmed[..80].TrimEnd();
        return string.IsNullOrWhiteSpace(title) ? type : title;
    }
}
