using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class PendingProposalTests
{
    [Fact]
    public async Task Pending_Proposals_Are_Returned_Newest_First()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        var baseTime = DateTimeOffset.Parse("2026-06-29T12:00:00Z");

        var older = BuildProposal(userId, baseTime, "older");
        var newer = BuildProposal(userId, baseTime.AddMinutes(1), "newer");
        db.CommandProposals.AddRange(older, newer);
        await db.SaveChangesAsync();

        var proposals = await workflow.GetPendingProposalsAsync(20, CancellationToken.None);

        Assert.Collection(
            proposals,
            first => Assert.Equal(newer.Id, first.ProposalId),
            second => Assert.Equal(older.Id, second.ProposalId));
    }

    [Fact]
    public async Task Pending_Proposals_Respect_Limit()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        var baseTime = DateTimeOffset.Parse("2026-06-29T12:00:00Z");

        db.CommandProposals.AddRange(
            BuildProposal(userId, baseTime, "older"),
            BuildProposal(userId, baseTime.AddMinutes(1), "newer"));
        await db.SaveChangesAsync();

        var proposals = await workflow.GetPendingProposalsAsync(1, CancellationToken.None);

        var proposal = Assert.Single(proposals);
        Assert.Contains("newer", proposal.PayloadJson);
    }

    [Fact]
    public async Task Pending_Proposals_Return_Proposed_Only()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        var baseTime = DateTimeOffset.Parse("2026-06-29T12:00:00Z");
        var rawInputId = Guid.NewGuid();
        var pending = BuildProposal(userId, baseTime, "pending", rawInputId);
        var committed = BuildProposal(userId, baseTime.AddMinutes(1), "committed");
        committed.Status = CommandProposalStatus.Committed;
        var rejected = BuildProposal(userId, baseTime.AddMinutes(2), "rejected");
        rejected.Status = CommandProposalStatus.Rejected;
        var failed = BuildProposal(userId, baseTime.AddMinutes(3), "failed");
        failed.Status = CommandProposalStatus.Failed;
        var confirmed = BuildProposal(userId, baseTime.AddMinutes(4), "confirmed");
        confirmed.Status = CommandProposalStatus.Confirmed;
        db.CommandProposals.AddRange(pending, committed, rejected, failed, confirmed);
        await db.SaveChangesAsync();

        var proposals = await workflow.GetPendingProposalsAsync(20, CancellationToken.None);

        var proposal = Assert.Single(proposals);
        Assert.Equal(pending.Id, proposal.ProposalId);
        Assert.Equal(pending.ToolName, proposal.ToolName);
        Assert.Equal(pending.PayloadJson, proposal.PayloadJson);
        Assert.Equal(pending.Confidence, proposal.Confidence);
        Assert.Equal(pending.ProposedAtUtc, proposal.CreatedAt);
        Assert.Equal(rawInputId, proposal.RawInputId);
        Assert.Equal(CommandProposalStatus.Proposed.ToString(), proposal.Status);
    }

    [Fact]
    public async Task Pending_Proposals_Exclude_Committed()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        var proposal = BuildProposal(userId, DateTimeOffset.Parse("2026-06-29T12:00:00Z"), "committed");
        proposal.Status = CommandProposalStatus.Committed;
        db.CommandProposals.Add(proposal);
        await db.SaveChangesAsync();

        var proposals = await workflow.GetPendingProposalsAsync(20, CancellationToken.None);

        Assert.Empty(proposals);
    }

    [Fact]
    public async Task Pending_Proposals_Exclude_Rejected()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        var proposal = BuildProposal(userId, DateTimeOffset.Parse("2026-06-29T12:00:00Z"), "rejected");
        proposal.Status = CommandProposalStatus.Rejected;
        db.CommandProposals.Add(proposal);
        await db.SaveChangesAsync();

        var proposals = await workflow.GetPendingProposalsAsync(20, CancellationToken.None);

        Assert.Empty(proposals);
    }

    [Fact]
    public async Task Confirmed_Proposal_Cannot_Appear_Again_As_Pending()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Log weight 96.1 kg"),
            CancellationToken.None);
        Assert.NotNull(response.Proposal);

        var confirm = await workflow.ConfirmProposalAsync(
            response.Proposal.ProposalId,
            userId,
            CancellationToken.None);
        var confirmAgain = await workflow.ConfirmProposalAsync(
            response.Proposal.ProposalId,
            userId,
            CancellationToken.None);

        Assert.True(confirm.Success);
        Assert.False(confirmAgain.Success);
        Assert.Equal("Proposal already committed.", confirmAgain.Message);
        Assert.Empty(await workflow.GetPendingProposalsAsync(20, CancellationToken.None));
        Assert.Equal(CommandProposalStatus.Committed, (await db.CommandProposals.SingleAsync()).Status);
    }

    [Fact]
    public async Task Reject_Removes_Proposal_From_Pending()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        var proposal = BuildProposal(userId, DateTimeOffset.Parse("2026-06-29T12:00:00Z"), "reject-me");
        db.CommandProposals.Add(proposal);
        await db.SaveChangesAsync();

        var reject = await workflow.RejectProposalAsync(proposal.Id, userId, CancellationToken.None);

        Assert.True(reject.Success);
        Assert.Empty(await workflow.GetPendingProposalsAsync(20, CancellationToken.None));
        Assert.Equal(CommandProposalStatus.Rejected, (await db.CommandProposals.SingleAsync()).Status);
    }

    private static CommandProposal BuildProposal(
        Guid userId,
        DateTimeOffset proposedAtUtc,
        string marker,
        Guid? rawInputId = null)
    {
        return new CommandProposal
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RawInputId = rawInputId,
            ToolName = "log_weight",
            PayloadJson = $$"""{"measuredAtUtc":"{{proposedAtUtc:O}}","enteredValue":96.1,"enteredUnit":"kg","weightKg":96.1,"marker":"{{marker}}"}""",
            Confidence = 0.90m,
            Status = CommandProposalStatus.Proposed,
            ProposedAtUtc = proposedAtUtc
        };
    }

    private static ChatWorkflowService BuildWorkflow(CoachDbContext db)
    {
        var intentClassifier = new RegexIntentClassifier();
        var commandExtractors = new ICommandExtractor[]
        {
            new LogWeightCommandExtractor(),
            new LogRunCommandExtractor(),
            new LogMealCommandExtractor()
        };
        var intentRouter = new IntentRouter(commandExtractors);
        var planner = new RuleBasedConversationPlanner(intentClassifier, intentRouter);
        var tools = new IDomainTool[]
        {
            new LogWeightTool(),
            new LogRunTool(),
            new LogMealTool()
        };
        var registry = new DomainToolRegistry(tools);
        return new ChatWorkflowService(planner, registry, db);
    }

    private static CoachDbContext BuildDbContext()
    {
        var options = new DbContextOptionsBuilder<CoachDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new CoachDbContext(options);
    }
}
