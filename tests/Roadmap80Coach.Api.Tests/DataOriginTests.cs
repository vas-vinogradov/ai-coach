using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Cleanup;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class DataOriginTests
{
    [Fact]
    public async Task Chat_Request_Origin_Flows_To_RawInput_And_Committed_Log()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Log weight 90.12 kg", DataOrigins.SmokeTest),
            CancellationToken.None);
        Assert.NotNull(response.Proposal);

        var confirm = await workflow.ConfirmProposalAsync(response.Proposal.ProposalId, userId, CancellationToken.None);

        Assert.True(confirm.Success);
        Assert.Equal(DataOrigins.SmokeTest, (await db.RawInputs.SingleAsync()).Origin);
        Assert.Equal(DataOrigins.SmokeTest, (await db.WeightLogs.SingleAsync()).Origin);
    }

    [Fact]
    public async Task Chat_Request_Origin_Defaults_To_RealUser()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Log weight 91.23 kg"),
            CancellationToken.None);
        Assert.NotNull(response.Proposal);

        var confirm = await workflow.ConfirmProposalAsync(response.Proposal.ProposalId, userId, CancellationToken.None);

        Assert.True(confirm.Success);
        Assert.Equal(DataOrigins.RealUser, (await db.RawInputs.SingleAsync()).Origin);
        Assert.Equal(DataOrigins.RealUser, (await db.WeightLogs.SingleAsync()).Origin);
    }

    [Fact]
    public async Task Cleanup_Requires_Confirmation_And_Removes_Only_NonReal_Data()
    {
        await using var db = BuildDbContext();
        var service = new DataCleanupService(db);
        var realRaw = new RawInput
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            SourceType = "chat_text",
            RawMessage = "real",
            Origin = DataOrigins.RealUser,
            ReceivedAtUtc = DateTimeOffset.UtcNow,
            CorrelationId = Guid.NewGuid(),
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        var smokeRaw = new RawInput
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            SourceType = "chat_text",
            RawMessage = "smoke",
            Origin = DataOrigins.SmokeTest,
            ReceivedAtUtc = DateTimeOffset.UtcNow,
            CorrelationId = Guid.NewGuid(),
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        db.RawInputs.AddRange(realRaw, smokeRaw);
        db.WeightLogs.AddRange(
            new WeightLog
            {
                Id = Guid.NewGuid(),
                UserId = realRaw.UserId,
                MeasuredAtUtc = DateTimeOffset.UtcNow,
                WeightKg = 90,
                EnteredValue = 90,
                EnteredUnit = "kg",
                Source = "chat",
                Origin = DataOrigins.RealUser,
                CreatedAtUtc = DateTimeOffset.UtcNow
            },
            new WeightLog
            {
                Id = Guid.NewGuid(),
                UserId = smokeRaw.UserId,
                MeasuredAtUtc = DateTimeOffset.UtcNow,
                WeightKg = 91,
                EnteredValue = 91,
                EnteredUnit = "kg",
                Source = "chat",
                Origin = DataOrigins.SmokeTest,
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
        db.CaptureLogs.Add(new CaptureLog
        {
            Id = Guid.NewGuid(),
            UserId = smokeRaw.UserId,
            EntryType = "note",
            OccurredAtUtc = DateTimeOffset.UtcNow,
            Title = "Note",
            Details = "smoke",
            Source = "chat",
            Origin = DataOrigins.CodexTest,
            InferredFrom = "test",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        db.CommandProposals.Add(new CommandProposal
        {
            Id = Guid.NewGuid(),
            UserId = smokeRaw.UserId,
            RawInputId = smokeRaw.Id,
            ToolName = "log_weight",
            PayloadJson = "{}",
            Status = CommandProposalStatus.Proposed,
            ProposedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        var rejected = await service.DeleteNonRealDataAsync("nope", CancellationToken.None);
        var cleaned = await service.DeleteNonRealDataAsync(DataCleanupService.ConfirmationText, CancellationToken.None);

        Assert.False(rejected.Success);
        Assert.True(cleaned.Success);
        Assert.Equal(1, await db.WeightLogs.CountAsync());
        Assert.Equal(DataOrigins.RealUser, (await db.WeightLogs.SingleAsync()).Origin);
        Assert.Empty(await db.CaptureLogs.ToListAsync());
        Assert.Single(await db.RawInputs.ToListAsync());
        Assert.Equal(DataOrigins.RealUser, (await db.RawInputs.SingleAsync()).Origin);
        Assert.Empty(await db.CommandProposals.ToListAsync());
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
