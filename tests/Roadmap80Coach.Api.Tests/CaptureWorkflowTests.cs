using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class CaptureWorkflowTests
{
    [Theory]
    [InlineData("Slept 7.5 hours", "sleep")]
    [InlineData("Nap 25 minutes", "nap")]
    [InlineData("Symptom: headache mild", "symptom")]
    [InlineData("Note: travel day", "note")]
    [InlineData("Water 24 oz", "water")]
    [InlineData("Took magnesium", "supplement")]
    public async Task Supported_Capture_Domains_Create_Proposal_And_Commit(string message, string entryType)
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(new ChatMessageRequest(userId, message), CancellationToken.None);
        Assert.NotNull(response.Proposal);

        var result = await workflow.ConfirmProposalAsync(response.Proposal.ProposalId, userId, CancellationToken.None);

        Assert.True(result.Success);
        var capture = await db.CaptureLogs.SingleAsync();
        Assert.Equal(entryType, capture.EntryType);
        Assert.Equal(CommandProposalStatus.Committed, (await db.CommandProposals.SingleAsync()).Status);
    }

    [Fact]
    public async Task Delete_Last_Capture_Soft_Deletes_Entry()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        db.CaptureLogs.Add(new CaptureLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            EntryType = "note",
            OccurredAtUtc = DateTimeOffset.UtcNow,
            Title = "Note",
            Details = "delete me",
            Source = "chat",
            InferredFrom = "test",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        var response = await workflow.ProcessChatMessageAsync(new ChatMessageRequest(userId, "Delete last note"), CancellationToken.None);
        Assert.NotNull(response.Proposal);
        var result = await workflow.ConfirmProposalAsync(response.Proposal.ProposalId, userId, CancellationToken.None);

        Assert.True(result.Success);
        var capture = await db.CaptureLogs.SingleAsync();
        Assert.Equal("deleted", capture.Status);
        Assert.NotNull(capture.DeletedAtUtc);
    }

    [Fact]
    public async Task Actually_Can_Update_Last_Capture()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        db.CaptureLogs.Add(new CaptureLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            EntryType = "sleep",
            OccurredAtUtc = DateTimeOffset.UtcNow,
            Title = "Sleep",
            Details = "6 hours",
            Amount = 6,
            Unit = "hours",
            Source = "chat",
            InferredFrom = "test",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        var response = await workflow.ProcessChatMessageAsync(new ChatMessageRequest(userId, "Actually sleep was 7 hours"), CancellationToken.None);
        Assert.NotNull(response.Proposal);
        var result = await workflow.ConfirmProposalAsync(response.Proposal.ProposalId, userId, CancellationToken.None);

        Assert.True(result.Success);
        var capture = await db.CaptureLogs.SingleAsync();
        Assert.Contains("7 hours", capture.Details);
        Assert.Equal(7, capture.Amount);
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
