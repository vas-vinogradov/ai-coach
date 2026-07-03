using System.Text.Json;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Domain.Tools;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Tools;

public sealed class LogMealTool : IDomainTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Name => ToolNames.LogMeal;

    public Task<ToolCommitResult> CommitAsync(CommandProposal proposal, CoachDbContext db, CancellationToken cancellationToken)
    {
        if (proposal.Status != CommandProposalStatus.Proposed)
        {
            return Task.FromResult(new ToolCommitResult(false, "Proposal is not in proposed state."));
        }

        LogMealPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<LogMealPayload>(proposal.PayloadJson, JsonOptions);
        }
        catch (JsonException)
        {
            return Task.FromResult(new ToolCommitResult(false, "Invalid proposal payload."));
        }

        if (payload is null)
        {
            return Task.FromResult(new ToolCommitResult(false, "Missing proposal payload."));
        }

        if (string.IsNullOrWhiteSpace(payload.MealType))
        {
            return Task.FromResult(new ToolCommitResult(false, "MealType is required."));
        }

        if (string.IsNullOrWhiteSpace(payload.Description))
        {
            return Task.FromResult(new ToolCommitResult(false, "Description is required."));
        }

        if (!IsValidCalories(payload.CaloriesKcal))
        {
            return Task.FromResult(new ToolCommitResult(false, "CaloriesKcal is outside allowed range."));
        }

        if (!IsValidMacro(payload.ProteinG))
        {
            return Task.FromResult(new ToolCommitResult(false, "ProteinG is outside allowed range."));
        }

        if (!IsValidMacro(payload.CarbsG))
        {
            return Task.FromResult(new ToolCommitResult(false, "CarbsG is outside allowed range."));
        }

        if (!IsValidMacro(payload.FatG))
        {
            return Task.FromResult(new ToolCommitResult(false, "FatG is outside allowed range."));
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

        db.MealLogs.Add(new MealLog
        {
            Id = Guid.NewGuid(),
            UserId = proposal.UserId,
            MealAtUtc = payload.MealAtUtc,
            MealType = payload.MealType,
            Description = payload.Description,
            CaloriesKcal = payload.CaloriesKcal,
            ProteinG = payload.ProteinG,
            CarbsG = payload.CarbsG,
            FatG = payload.FatG,
            Source = payload.Source,
            Origin = OriginResolver.ForProposal(proposal, db),
            InferredFrom = payload.InferredFrom,
            Confidence = payload.Confidence,
            Notes = payload.Notes,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        proposal.Status = CommandProposalStatus.Committed;
        proposal.DecidedAtUtc = DateTimeOffset.UtcNow;

        return Task.FromResult(new ToolCommitResult(true, "Meal entry committed."));
    }

    private static bool IsValidCalories(int? value)
    {
        return value is null or >= 0 and <= 10000;
    }

    private static bool IsValidMacro(decimal? value)
    {
        return value is null or >= 0m and <= 1000m;
    }
}
