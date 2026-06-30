using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class ChatHistoryTests
{
    [Fact]
    public async Task Chat_History_Returns_Recent_Messages_Oldest_To_Newest()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        var baseTime = DateTimeOffset.Parse("2026-06-29T12:00:00Z");

        db.ChatMessages.AddRange(
            BuildMessage(userId, "user", "oldest", baseTime),
            BuildMessage(userId, "assistant", "middle", baseTime.AddMinutes(1)),
            BuildMessage(userId, "user", "newest", baseTime.AddMinutes(2)));
        await db.SaveChangesAsync();

        var messages = await workflow.GetRecentMessagesAsync(100, CancellationToken.None);

        Assert.Collection(
            messages,
            first => Assert.Equal("oldest", first.Content),
            second => Assert.Equal("middle", second.Content),
            third => Assert.Equal("newest", third.Content));
    }

    [Fact]
    public async Task Chat_History_Limit_Keeps_Most_Recent_Then_Returns_Oldest_To_Newest()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();
        var baseTime = DateTimeOffset.Parse("2026-06-29T12:00:00Z");

        db.ChatMessages.AddRange(
            BuildMessage(userId, "user", "one", baseTime),
            BuildMessage(userId, "assistant", "two", baseTime.AddMinutes(1)),
            BuildMessage(userId, "user", "three", baseTime.AddMinutes(2)));
        await db.SaveChangesAsync();

        var messages = await workflow.GetRecentMessagesAsync(2, CancellationToken.None);

        Assert.Collection(
            messages,
            first => Assert.Equal("two", first.Content),
            second => Assert.Equal("three", second.Content));
    }

    [Fact]
    public async Task Process_Chat_Message_Persists_User_And_Assistant_Messages()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Log weight 96.1"),
            CancellationToken.None);

        var messages = await workflow.GetRecentMessagesAsync(100, CancellationToken.None);

        Assert.Collection(
            messages,
            first =>
            {
                Assert.Equal("user", first.Role);
                Assert.Equal("Log weight 96.1", first.Content);
            },
            second =>
            {
                Assert.Equal("assistant", second.Role);
                Assert.Equal("I parsed a weight log. Confirm to commit it.", second.Content);
            });
    }

    private static ChatMessage BuildMessage(Guid userId, string role, string content, DateTimeOffset createdAtUtc)
    {
        return new ChatMessage
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Role = role,
            Content = content,
            CreatedAtUtc = createdAtUtc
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
