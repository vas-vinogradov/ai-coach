using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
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

    private static CommandProposal BuildProposal(Guid userId, DateTimeOffset proposedAtUtc, string marker)
    {
        return new CommandProposal
        {
            Id = Guid.NewGuid(),
            UserId = userId,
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
