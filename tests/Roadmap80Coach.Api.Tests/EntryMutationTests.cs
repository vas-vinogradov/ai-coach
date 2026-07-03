using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Application.Entries;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class EntryMutationTests
{
    [Fact]
    public async Task Edit_Weight_Updates_Value()
    {
        await using var db = BuildDbContext();
        var log = new WeightLog
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            MeasuredAtUtc = DateTimeOffset.UtcNow,
            EnteredValue = 210m,
            EnteredUnit = "lb",
            WeightKg = 95.254m,
            Source = "chat",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.WeightLogs.Add(log);
        await db.SaveChangesAsync();

        var service = new EntryMutationService(db);
        var result = await service.UpdateAsync("weight", log.Id, new UpdateEntryRequest(93.5m, null, null, null, null, null), CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(93.5m, log.WeightKg);
        Assert.Equal(93.5m, log.EnteredValue);
        Assert.Equal("kg", log.EnteredUnit);
        Assert.NotNull(log.UpdatedAtUtc);
    }

    [Fact]
    public async Task Edit_Meal_Updates_Calories()
    {
        await using var db = BuildDbContext();
        var meal = new MealLog
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            MealAtUtc = DateTimeOffset.UtcNow,
            MealType = "lunch",
            Description = "rice bowl",
            CaloriesKcal = 800,
            Source = "chat",
            InferredFrom = "test",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.MealLogs.Add(meal);
        await db.SaveChangesAsync();

        var service = new EntryMutationService(db);
        var result = await service.UpdateAsync("meal", meal.Id, new UpdateEntryRequest(null, null, 950, null, null, null), CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(950, meal.CaloriesKcal);
        Assert.Equal("rice bowl", meal.Description);
    }

    [Fact]
    public async Task Edit_Run_Updates_Distance()
    {
        await using var db = BuildDbContext();
        var run = new RunLog
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            DistanceM = 8047,
            DurationS = 3300,
            EnteredDistance = 5m,
            EnteredDistanceUnit = "mi",
            EnteredDuration = "55 minutes",
            StartedAtUtc = DateTimeOffset.UtcNow,
            Source = "chat",
            InferredFrom = "test",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.RunLogs.Add(run);
        await db.SaveChangesAsync();

        var service = new EntryMutationService(db);
        var result = await service.UpdateAsync("run", run.Id, new UpdateEntryRequest(null, 6.2m, null, null, null, null), CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(6.2m, run.EnteredDistance);
        Assert.Equal(9978, run.DistanceM);
    }

    [Fact]
    public async Task Edit_Run_Updates_Notes_Hr_And_Rpe()
    {
        await using var db = BuildDbContext();
        var run = new RunLog
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            DistanceM = 8047,
            DurationS = 3300,
            EnteredDistance = 5m,
            EnteredDistanceUnit = "mi",
            EnteredDuration = "55 minutes",
            StartedAtUtc = DateTimeOffset.UtcNow,
            Source = "chat",
            InferredFrom = "test",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.RunLogs.Add(run);
        await db.SaveChangesAsync();

        var service = new EntryMutationService(db);
        var result = await service.UpdateAsync(
            "run",
            run.Id,
            new UpdateEntryRequest(null, null, null, null, null, null, "speed changed late", 140, 154, 4),
            CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(8047, run.DistanceM);
        Assert.Equal("speed changed late", run.Notes);
        Assert.Equal(140, run.AvgHr);
        Assert.Equal(154, run.MaxHr);
        Assert.Equal(4, run.Rpe);
    }

    [Fact]
    public async Task Delete_Entry_Hides_From_Recent()
    {
        await using var db = BuildDbContext();
        var userId = Guid.NewGuid();
        var deleted = new MealLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MealAtUtc = DateTimeOffset.UtcNow,
            MealType = "dinner",
            Description = "mistake",
            Source = "chat",
            InferredFrom = "test",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        var remaining = new MealLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MealAtUtc = DateTimeOffset.UtcNow.AddMinutes(-5),
            MealType = "lunch",
            Description = "real meal",
            Source = "chat",
            InferredFrom = "test",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.MealLogs.AddRange(deleted, remaining);
        await db.SaveChangesAsync();

        var mutation = new EntryMutationService(db);
        var result = await mutation.DeleteAsync("meal", deleted.Id, CancellationToken.None);
        var recent = await new RecentEntriesService(db).GetRecentAsync(20, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("deleted", deleted.Status);
        Assert.NotNull(deleted.DeletedAtUtc);
        Assert.DoesNotContain(recent, x => x.Id == deleted.Id);
        Assert.Contains(recent, x => x.Id == remaining.Id);
    }

    [Fact]
    public async Task Delete_Does_Not_Remove_Unrelated_Real_Entries()
    {
        await using var db = BuildDbContext();
        var userId = Guid.NewGuid();
        var deleted = new WeightLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MeasuredAtUtc = DateTimeOffset.UtcNow,
            EnteredValue = 94m,
            EnteredUnit = "kg",
            WeightKg = 94m,
            Source = "chat",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        var unrelated = new WeightLog
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            MeasuredAtUtc = DateTimeOffset.UtcNow,
            EnteredValue = 88m,
            EnteredUnit = "kg",
            WeightKg = 88m,
            Source = "chat",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.WeightLogs.AddRange(deleted, unrelated);
        await db.SaveChangesAsync();

        var result = await new EntryMutationService(db).DeleteAsync("weight", deleted.Id, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(2, await db.WeightLogs.CountAsync());
        Assert.Equal("deleted", deleted.Status);
        Assert.Equal("active", unrelated.Status);
        Assert.Equal(DataOrigins.RealUser, unrelated.Origin);
    }

    [Fact]
    public async Task Chat_Correction_Can_Update_Last_Meal_And_Run()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        db.MealLogs.Add(new MealLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MealAtUtc = DateTimeOffset.UtcNow,
            MealType = "lunch",
            Description = "bowl",
            CaloriesKcal = 700,
            Source = "chat",
            InferredFrom = "test",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        db.RunLogs.Add(new RunLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            DistanceM = 8047,
            DurationS = 3300,
            EnteredDistance = 5m,
            EnteredDistanceUnit = "mi",
            EnteredDuration = "55 minutes",
            StartedAtUtc = DateTimeOffset.UtcNow,
            Source = "chat",
            InferredFrom = "test",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        var mealResponse = await workflow.ProcessChatMessageAsync(new ChatMessageRequest(userId, "Actually lunch was 950 kcal"), CancellationToken.None);
        Assert.NotNull(mealResponse.Proposal);
        Assert.Equal("update_entry", mealResponse.Proposal!.ToolName);
        Assert.True((await workflow.ConfirmProposalAsync(mealResponse.Proposal.ProposalId, userId, CancellationToken.None)).Success);

        var runResponse = await workflow.ProcessChatMessageAsync(new ChatMessageRequest(userId, "Actually run was 6.2 miles"), CancellationToken.None);
        Assert.NotNull(runResponse.Proposal);
        Assert.Equal("update_entry", runResponse.Proposal!.ToolName);
        Assert.True((await workflow.ConfirmProposalAsync(runResponse.Proposal.ProposalId, userId, CancellationToken.None)).Success);

        Assert.Equal(950, await db.MealLogs.Select(x => x.CaloriesKcal).SingleAsync());
        Assert.Equal(9978, await db.RunLogs.Select(x => x.DistanceM).SingleAsync());
    }

    [Fact]
    public async Task Chat_Correction_Can_Delete_Last_Meal()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        var meal = new MealLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MealAtUtc = DateTimeOffset.UtcNow,
            MealType = "dinner",
            Description = "mistake",
            Source = "chat",
            InferredFrom = "test",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.MealLogs.Add(meal);
        await db.SaveChangesAsync();

        var response = await workflow.ProcessChatMessageAsync(new ChatMessageRequest(userId, "Delete last meal"), CancellationToken.None);

        Assert.NotNull(response.Proposal);
        Assert.Equal("delete_entry", response.Proposal!.ToolName);
        Assert.True((await workflow.ConfirmProposalAsync(response.Proposal.ProposalId, userId, CancellationToken.None)).Success);
        Assert.Equal("deleted", meal.Status);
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
