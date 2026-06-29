using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class RunLoggingWorkflowTests
{
    [Fact]
    public async Task Proposal_Only_Does_Not_Write_RunLog()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Log run 5 miles in 55 minutes"),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);
        Assert.Equal("log_run", response.Proposal!.ToolName);
        Assert.Equal(1, await db.RawInputs.CountAsync());
        Assert.Equal(1, await db.CommandProposals.CountAsync());
        Assert.Equal(0, await db.RunLogs.CountAsync());

        var rawInput = await db.RawInputs.SingleAsync();
        Assert.Equal(userId, rawInput.UserId);
        Assert.Equal("chat_text", rawInput.SourceType);
        Assert.Equal("Log run 5 miles in 55 minutes", rawInput.RawMessage);

        var proposal = await db.CommandProposals.SingleAsync();
        Assert.Equal(CommandProposalStatus.Proposed, proposal.Status);
        Assert.Equal(rawInput.Id, proposal.RawInputId);
    }

    [Fact]
    public async Task Confirm_Writes_RunLog_With_Miles_And_Duration_Conversion()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Log run 5 miles in 55 minutes"),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);

        var proposalId = response.Proposal!.ProposalId;
        var result = await workflow.ConfirmProposalAsync(proposalId, userId, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(1, await db.RunLogs.CountAsync());

        var run = await db.RunLogs.SingleAsync();
        Assert.Equal(8047, run.DistanceM);
        Assert.Equal(3300, run.DurationS);
        Assert.Equal(5m, run.EnteredDistance);
        Assert.Equal("mi", run.EnteredDistanceUnit);
        Assert.Equal("in 55 minutes", run.EnteredDuration);
        Assert.Equal("chat", run.Source);
        Assert.Equal("rule_based_text", run.InferredFrom);
        Assert.Equal(0.90m, run.Confidence);
    }

    [Fact]
    public async Task Confirm_Writes_RunLog_With_Clock_Duration_And_Metrics()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Ran 10.01 miles 2:17:08 avg HR 138 RPE 5"),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);

        var proposalId = response.Proposal!.ProposalId;
        var result = await workflow.ConfirmProposalAsync(proposalId, userId, CancellationToken.None);

        Assert.True(result.Success);
        var run = await db.RunLogs.SingleAsync();

        Assert.Equal(16110, run.DistanceM);
        Assert.Equal(8228, run.DurationS);
        Assert.Equal(10.01m, run.EnteredDistance);
        Assert.Equal("mi", run.EnteredDistanceUnit);
        Assert.Equal("2:17:08", run.EnteredDuration);
        Assert.Equal(138, run.AvgHr);
        Assert.Equal(5, run.Rpe);
        Assert.Equal("chat", run.Source);
        Assert.Equal("rule_based_text", run.InferredFrom);
        Assert.Equal(0.90m, run.Confidence);
    }

    [Theory]
    [InlineData("Ran 10 miles 1:20:00 avg HR 999", "AvgHr is outside plausible range.")]
    [InlineData("Ran 10 miles 1:20:00 RPE 11", "RPE must be between 1 and 10 when provided.")]
    public async Task Confirm_Rejects_Invalid_Run_Metrics(string message, string expectedMessage)
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, message),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);

        var proposalId = response.Proposal!.ProposalId;
        var result = await workflow.ConfirmProposalAsync(proposalId, userId, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(expectedMessage, result.Message);
        Assert.Equal(0, await db.RunLogs.CountAsync());

        var proposal = await db.CommandProposals.SingleAsync();
        Assert.Equal(CommandProposalStatus.Failed, proposal.Status);
    }

    private static ChatWorkflowService BuildWorkflow(CoachDbContext db)
    {
        var intentClassifier = new RegexIntentClassifier();
        var commandExtractors = new ICommandExtractor[]
        {
            new LogWeightCommandExtractor(),
            new LogRunCommandExtractor()
        };
        var intentRouter = new IntentRouter(commandExtractors);
        var planner = new RuleBasedConversationPlanner(intentClassifier, intentRouter);
        var tools = new IDomainTool[]
        {
            new LogWeightTool(),
            new LogRunTool()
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
