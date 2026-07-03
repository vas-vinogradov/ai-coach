using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Application.Entries;
using Roadmap80Coach.Api.Application.Friction;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class FrictionWorkflowTests
{
    [Theory]
    [InlineData("Friction: editing meals takes too many taps", "friction", "meals", "medium")]
    [InlineData("Bug: pending proposal stayed after confirm", "bug", "proposals", "high")]
    [InlineData("Idea: water should be one tap", "idea", "capture", "medium")]
    public async Task Friction_Commands_Create_Proposal_And_Commit(
        string message,
        string expectedType,
        string expectedArea,
        string expectedSeverity)
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(new ChatMessageRequest(userId, message), CancellationToken.None);

        Assert.NotNull(response.Proposal);
        Assert.Equal("log_friction", response.Proposal!.ToolName);
        Assert.Equal(0, await db.FrictionLogs.CountAsync());

        var result = await workflow.ConfirmProposalAsync(response.Proposal.ProposalId, userId, CancellationToken.None);

        Assert.True(result.Success);
        var log = await db.FrictionLogs.SingleAsync();
        Assert.Equal(expectedType, log.Type);
        Assert.Equal(expectedArea, log.Area);
        Assert.Equal(expectedSeverity, log.Severity);
        Assert.Equal("open", log.Status);
        Assert.Contains(message.Split(':')[1].Trim(), log.Description);
    }

    [Fact]
    public async Task Open_Friction_Service_Returns_Open_Only()
    {
        await using var db = BuildDbContext();
        db.FrictionLogs.AddRange(
            new FrictionLog
            {
                Id = Guid.NewGuid(),
                UserId = Guid.NewGuid(),
                Type = "bug",
                Title = "Open bug",
                Description = "open",
                Area = "proposals",
                Severity = "high",
                Status = "open",
                CreatedAtUtc = DateTimeOffset.UtcNow
            },
            new FrictionLog
            {
                Id = Guid.NewGuid(),
                UserId = Guid.NewGuid(),
                Type = "idea",
                Title = "Fixed idea",
                Description = "fixed",
                Area = "capture",
                Severity = "medium",
                Status = "fixed",
                CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1)
            });
        await db.SaveChangesAsync();

        var logs = await new FrictionLogService(db).GetOpenAsync(20, CancellationToken.None);

        Assert.Single(logs);
        Assert.Equal("Open bug", logs[0].Title);
    }

    [Fact]
    public async Task Friction_Does_Not_Appear_In_Recent_Health_Timeline()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Friction: editing meals takes too many taps"),
            CancellationToken.None);
        Assert.NotNull(response.Proposal);
        Assert.True((await workflow.ConfirmProposalAsync(response.Proposal!.ProposalId, userId, CancellationToken.None)).Success);

        var recent = await new RecentEntriesService(db).GetRecentAsync(50, CancellationToken.None);

        Assert.Empty(recent);
        Assert.Single(await new FrictionLogService(db).GetOpenAsync(50, CancellationToken.None));
    }

    private static ChatWorkflowService BuildWorkflow(CoachDbContext db)
    {
        var intentClassifier = new RegexIntentClassifier();
        var commandExtractors = new ICommandExtractor[]
        {
            new DeleteLastEntryCommandExtractor(),
            new UpdateLastEntryCommandExtractor(),
            new LogWeightCommandExtractor(),
            new LogRunCommandExtractor(),
            new LogMealCommandExtractor(),
            new LogFrictionCommandExtractor(),
            new LogCaptureCommandExtractor()
        };
        var intentRouter = new IntentRouter(commandExtractors);
        var planner = new RuleBasedConversationPlanner(intentClassifier, intentRouter);
        var tools = new IDomainTool[]
        {
            new LogWeightTool(),
            new LogRunTool(),
            new LogMealTool(),
            new LogCaptureTool(),
            new LogFrictionTool(),
            new DeleteLastEntryTool(),
            new UpdateLastEntryTool(),
            new DeleteEntryTool(),
            new UpdateEntryTool()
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
