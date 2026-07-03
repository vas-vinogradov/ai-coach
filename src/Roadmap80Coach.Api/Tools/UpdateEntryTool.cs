using System.Text.Json;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Domain.Tools;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Tools;

public sealed class UpdateEntryTool : IDomainTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Name => ToolNames.UpdateEntry;

    public async Task<ToolCommitResult> CommitAsync(CommandProposal proposal, CoachDbContext db, CancellationToken cancellationToken)
    {
        if (proposal.Status != CommandProposalStatus.Proposed) return new ToolCommitResult(false, "Proposal is not in proposed state.");
        var payload = JsonSerializer.Deserialize<UpdateEntryPayload>(proposal.PayloadJson, JsonOptions);
        if (payload is null || string.IsNullOrWhiteSpace(payload.EntryType)) return new ToolCommitResult(false, "EntryType is required.");
        var updated = await EntryMutationHelpers.UpdateAsync(db, proposal.UserId, payload, cancellationToken);
        if (!updated) return new ToolCommitResult(false, $"No editable {payload.EntryType} entry found.");
        proposal.Status = CommandProposalStatus.Committed;
        proposal.DecidedAtUtc = DateTimeOffset.UtcNow;
        return new ToolCommitResult(true, $"{payload.EntryType} entry updated.");
    }
}
