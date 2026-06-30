using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class WeightLoggingWorkflowTests
{
    [Fact]
    public void Planner_Creates_One_LogWeight_PlannedCommand()
    {
        var planner = BuildPlanner();

        var plan = planner.Plan("Log weight 97.1 kg", DateTimeOffset.UtcNow);

        Assert.Equal(ConversationResponseType.ProposeCommands, plan.ResponseType);
        var plannedCommand = Assert.Single(plan.PlannedCommands);
        Assert.Equal("log_weight", plannedCommand.ToolName);
        Assert.Equal(0.90m, plannedCommand.Confidence);
        Assert.Empty(plan.ClarificationQuestions);
    }

    [Fact]
    public async Task Proposal_Only_Does_Not_Write_WeightLog()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "I weighed 82.4 kg today"),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);
        Assert.Equal("log_weight", response.Proposal!.ToolName);
        Assert.Equal(1, await db.RawInputs.CountAsync());
        Assert.Equal(1, await db.CommandProposals.CountAsync());
        Assert.Equal(0, await db.WeightLogs.CountAsync());

        var rawInput = await db.RawInputs.SingleAsync();
        Assert.Equal(userId, rawInput.UserId);
        Assert.Equal("chat_text", rawInput.SourceType);
        Assert.Equal("I weighed 82.4 kg today", rawInput.RawMessage);
        Assert.NotEqual(Guid.Empty, rawInput.CorrelationId);

        var proposal = await db.CommandProposals.SingleAsync();
        Assert.Equal(CommandProposalStatus.Proposed, proposal.Status);
        Assert.Equal(rawInput.Id, proposal.RawInputId);
    }

    [Fact]
    public async Task Confirm_Completes_And_Writes_WeightLog()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "I weighed 180 lb this morning"),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);

        var proposalId = response.Proposal!.ProposalId;
        var result = await workflow.ConfirmProposalAsync(proposalId, userId, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(1, await db.WeightLogs.CountAsync());

        var proposal = await db.CommandProposals.SingleAsync();
        Assert.Equal(CommandProposalStatus.Committed, proposal.Status);

        var log = await db.WeightLogs.SingleAsync();
        Assert.Equal(180m, log.EnteredValue);
        Assert.Equal("lb", log.EnteredUnit);
        Assert.InRange(log.WeightKg, 81.6m, 81.7m);
    }

    [Theory]
    [InlineData("Weight 96.1")]
    [InlineData("Log weight 96.1")]
    public async Task Bare_Weight_With_Weight_Cue_Defaults_To_Kg(string message)
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, message),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);
        Assert.Equal("log_weight", response.Proposal!.ToolName);

        var result = await workflow.ConfirmProposalAsync(response.Proposal.ProposalId, userId, CancellationToken.None);

        Assert.True(result.Success);
        var log = await db.WeightLogs.SingleAsync();
        Assert.Equal(96.1m, log.EnteredValue);
        Assert.Equal("kg", log.EnteredUnit);
        Assert.Equal(96.1m, log.WeightKg);
    }

    private static ChatWorkflowService BuildWorkflow(CoachDbContext db)
    {
        var planner = BuildPlanner();
        var tools = new IDomainTool[]
        {
            new LogWeightTool(),
            new LogRunTool()
        };
        var registry = new DomainToolRegistry(tools);
        return new ChatWorkflowService(planner, registry, db);
    }

    private static IConversationPlanner BuildPlanner()
    {
        var intentClassifier = new RegexIntentClassifier();
        var commandExtractors = new ICommandExtractor[]
        {
            new LogWeightCommandExtractor(),
            new LogRunCommandExtractor()
        };
        var intentRouter = new IntentRouter(commandExtractors);
        return new RuleBasedConversationPlanner(intentClassifier, intentRouter);
    }

    private static CoachDbContext BuildDbContext()
    {
        var options = new DbContextOptionsBuilder<CoachDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new CoachDbContext(options);
    }
}
