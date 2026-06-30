using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class MealLoggingWorkflowTests
{
    [Fact]
    public async Task Meal_Proposal_Does_Not_Write_Before_Confirm()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Breakfast: eggs, toast, coffee"),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);
        Assert.Equal("log_meal", response.Proposal!.ToolName);
        Assert.Equal(1, await db.RawInputs.CountAsync());
        Assert.Equal(1, await db.CommandProposals.CountAsync());
        Assert.Equal(0, await db.MealLogs.CountAsync());

        var proposal = await db.CommandProposals.SingleAsync();
        var rawInput = await db.RawInputs.SingleAsync();
        Assert.Equal(CommandProposalStatus.Proposed, proposal.Status);
        Assert.Equal(rawInput.Id, proposal.RawInputId);
    }

    [Fact]
    public async Task Confirm_Writes_One_Meal_Row()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Breakfast: eggs, toast, coffee"),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);

        var result = await workflow.ConfirmProposalAsync(
            response.Proposal!.ProposalId,
            userId,
            CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(1, await db.MealLogs.CountAsync());

        var meal = await db.MealLogs.SingleAsync();
        Assert.Equal(userId, meal.UserId);
        Assert.Equal("breakfast", meal.MealType);
        Assert.Equal("eggs, toast, coffee", meal.Description);
        Assert.Equal("chat", meal.Source);
        Assert.Equal("rule_based_text", meal.InferredFrom);
        Assert.Equal(0.85m, meal.Confidence);

        var proposal = await db.CommandProposals.SingleAsync();
        Assert.Equal(CommandProposalStatus.Committed, proposal.Status);
    }

    [Theory]
    [InlineData("Lunch 850 kcal chicken rice", "lunch", 850, null, "chicken rice")]
    [InlineData("Dinner 900 kcal, protein 55g", "dinner", 900, 55, "900 kcal, protein 55g")]
    public async Task Calories_And_Protein_Parse_When_Present(
        string message,
        string expectedMealType,
        int expectedCalories,
        int? expectedProtein,
        string expectedDescription)
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, message),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);

        var result = await workflow.ConfirmProposalAsync(
            response.Proposal!.ProposalId,
            userId,
            CancellationToken.None);

        Assert.True(result.Success);

        var meal = await db.MealLogs.SingleAsync();
        Assert.Equal(expectedMealType, meal.MealType);
        Assert.Equal(expectedCalories, meal.CaloriesKcal);
        Assert.Equal(expectedProtein, meal.ProteinG);
        Assert.Equal(expectedDescription, meal.Description);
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
