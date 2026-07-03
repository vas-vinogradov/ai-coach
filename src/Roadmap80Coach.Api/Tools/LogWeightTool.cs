using System.Text.Json;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Domain.Tools;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Tools;

public sealed class LogWeightTool : IDomainTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Name => ToolNames.LogWeight;

    public Task<ToolCommitResult> CommitAsync(CommandProposal proposal, CoachDbContext db, CancellationToken cancellationToken)
    {
        if (proposal.Status != CommandProposalStatus.Proposed)
        {
            return Task.FromResult(new ToolCommitResult(false, "Proposal is not in proposed state."));
        }

        LogWeightPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<LogWeightPayload>(proposal.PayloadJson, JsonOptions);
        }
        catch (JsonException)
        {
            return Task.FromResult(new ToolCommitResult(false, "Invalid proposal payload."));
        }

        if (payload is null)
        {
            return Task.FromResult(new ToolCommitResult(false, "Missing proposal payload."));
        }

        if (payload.WeightKg is < 20 or > 400)
        {
            return Task.FromResult(new ToolCommitResult(false, "WeightKg is outside allowed range."));
        }

        if (payload.EnteredValue <= 0)
        {
            return Task.FromResult(new ToolCommitResult(false, "Entered value must be positive."));
        }

        if (payload.EnteredUnit is not ("kg" or "lb"))
        {
            return Task.FromResult(new ToolCommitResult(false, "Entered unit must be kg or lb."));
        }

        db.WeightLogs.Add(new WeightLog
        {
            Id = Guid.NewGuid(),
            UserId = proposal.UserId,
            MeasuredAtUtc = payload.MeasuredAtUtc,
            EnteredValue = payload.EnteredValue,
            EnteredUnit = payload.EnteredUnit,
            WeightKg = payload.WeightKg,
            Source = "chat",
            Origin = OriginResolver.ForProposal(proposal, db),
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        proposal.Status = CommandProposalStatus.Committed;
        proposal.DecidedAtUtc = DateTimeOffset.UtcNow;

        return Task.FromResult(new ToolCommitResult(true, "Weight entry committed."));
    }
}
