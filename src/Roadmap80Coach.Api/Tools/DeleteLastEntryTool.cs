using System.Text.Json;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Domain.Tools;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Tools;

public sealed class DeleteLastEntryTool : IDomainTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Name => ToolNames.DeleteLastEntry;

    public async Task<ToolCommitResult> CommitAsync(CommandProposal proposal, CoachDbContext db, CancellationToken cancellationToken)
    {
        if (proposal.Status != CommandProposalStatus.Proposed)
        {
            return new ToolCommitResult(false, "Proposal is not in proposed state.");
        }

        DeleteLastEntryPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<DeleteLastEntryPayload>(proposal.PayloadJson, JsonOptions);
        }
        catch (JsonException)
        {
            return new ToolCommitResult(false, "Invalid proposal payload.");
        }

        if (payload is null || string.IsNullOrWhiteSpace(payload.EntryType))
        {
            return new ToolCommitResult(false, "EntryType is required.");
        }

        var entryType = EntryMutationHelpers.NormalizeEntryType(payload.EntryType);
        var deleted = await EntryMutationHelpers.SoftDeleteAsync(db, proposal.UserId, entryType, null, cancellationToken);

        if (!deleted)
        {
            return new ToolCommitResult(false, $"No {entryType} entry found to delete.");
        }

        proposal.Status = CommandProposalStatus.Committed;
        proposal.DecidedAtUtc = DateTimeOffset.UtcNow;
        return new ToolCommitResult(true, $"Last {entryType} entry deleted.");
    }

}
