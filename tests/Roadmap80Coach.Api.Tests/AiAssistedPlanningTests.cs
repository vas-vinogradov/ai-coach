using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class AiAssistedPlanningTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Ai_Enabled_Does_Not_Use_Rule_Based_Semantic_Extraction()
    {
        var payload = JsonSerializer.Serialize(new LogFrictionPayload
        {
            Type = "friction",
            Title = "AI path marker",
            Description = "AI path marker",
            Area = "general",
            Severity = "medium"
        }, JsonOptions);
        var fakeAi = new FakeAiConversationPlanner(new ConversationPlan(
            ConversationResponseType.ProposeCommands,
            new[]
            {
                new PlannedCommand("log_friction", payload, 0.91m, "AI path", "ai_assisted")
            },
            Array.Empty<string>(),
            0.91m,
            "AI path"));
        var planner = BuildCompositePlanner(fakeAi);

        var plan = planner.Plan("Log weight 97.1 kg", DateTimeOffset.UtcNow);

        var command = Assert.Single(plan.PlannedCommands);
        Assert.Equal("log_friction", command.ToolName);
        Assert.Equal("ai_assisted", command.Source);
        Assert.Equal(1, fakeAi.CallCount);
    }

    [Fact]
    public void Ai_Enabled_Does_Not_Fallback_To_Rule_Based_When_Ai_Returns_Unsupported()
    {
        var fakeAi = new FakeAiConversationPlanner(new ConversationPlan(
            ConversationResponseType.Unsupported,
            Array.Empty<PlannedCommand>(),
            Array.Empty<string>(),
            0m,
            "AI unsupported"));
        var planner = BuildCompositePlanner(fakeAi);

        var plan = planner.Plan("Log weight 97.1 kg", DateTimeOffset.UtcNow);

        Assert.Equal(ConversationResponseType.Unsupported, plan.ResponseType);
        Assert.Empty(plan.PlannedCommands);
        Assert.Equal(1, fakeAi.CallCount);
    }

    [Fact]
    public void Ai_Disabled_Stores_Evidence_And_Creates_No_Semantic_Plan()
    {
        var fakeAi = new FakeAiConversationPlanner(new ConversationPlan(
            ConversationResponseType.Unsupported,
            Array.Empty<PlannedCommand>(),
            Array.Empty<string>(),
            0m,
            "AI should not be called"));
        var planner = BuildCompositePlanner(fakeAi, aiEnabled: false);

        var plan = planner.Plan("Log weight 97.1 kg", DateTimeOffset.UtcNow);

        Assert.Equal(ConversationResponseType.Clarify, plan.ResponseType);
        Assert.Empty(plan.PlannedCommands);
        Assert.Contains("AI interpretation is unavailable", Assert.Single(plan.ClarificationQuestions));
        Assert.NotNull(plan.Diagnostics);
        Assert.False(plan.Diagnostics!.AiAvailable);
        Assert.False(plan.Diagnostics.AiRequestSent);
        Assert.False(plan.Diagnostics.AiResponseReceived);
        Assert.False(plan.Diagnostics.FallbackUsed);
        Assert.NotNull(plan.Diagnostics.FailureReason);
        Assert.Equal(0, fakeAi.CallCount);
    }

    [Fact]
    public void Ai_Enabled_Calls_Ai_For_Former_Rule_Based_Failure()
    {
        var payload = JsonSerializer.Serialize(new LogFrictionPayload
        {
            Type = "friction",
            Title = "Meal editing takes too many taps",
            Description = "Meal editing takes too many taps",
            Area = "meals",
            Severity = "medium"
        }, JsonOptions);
        var fakeAi = new FakeAiConversationPlanner(new ConversationPlan(
            ConversationResponseType.ProposeCommands,
            new[]
            {
                new PlannedCommand("log_friction", payload, 0.89m, "AI fallback", "ai_assisted")
            },
            Array.Empty<string>(),
            0.89m,
            "AI fallback"));
        var planner = BuildCompositePlanner(fakeAi);

        var plan = planner.Plan("Meal editing takes too many taps", DateTimeOffset.UtcNow);

        var command = Assert.Single(plan.PlannedCommands);
        Assert.Equal("log_friction", command.ToolName);
        Assert.Equal("ai_assisted", command.Source);
        Assert.Equal(1, fakeAi.CallCount);
    }

    [Fact]
    public async Task Ai_Disabled_Chat_Stores_Raw_Input_And_Creates_No_Proposal()
    {
        await using var db = BuildDbContext();
        var fakeAi = new FakeAiConversationPlanner(new ConversationPlan(
            ConversationResponseType.Unsupported,
            Array.Empty<PlannedCommand>(),
            Array.Empty<string>(),
            0m,
            "AI should not be called"));
        var workflow = BuildWorkflow(db, fakeAi, aiEnabled: false);
        var userId = Guid.NewGuid();

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Log weight 97.1 kg"),
            CancellationToken.None);

        Assert.Equal("AI interpretation is unavailable, so I saved your message as evidence but did not create a proposal.", response.AssistantMessage);
        Assert.Null(response.Proposal);
        Assert.NotNull(response.Diagnostics);
        Assert.False(response.Diagnostics!.AiAvailable);
        Assert.False(response.Diagnostics.AiRequestSent);
        Assert.False(response.Diagnostics.AiResponseReceived);
        Assert.False(response.Diagnostics.FallbackUsed);
        Assert.Equal(1, await db.RawInputs.CountAsync());
        Assert.Equal(0, await db.CommandProposals.CountAsync());
        Assert.Equal(0, fakeAi.CallCount);
    }

    [Theory]
    [InlineData("Ran 3 miles in 30 minutes")]
    [InlineData("Lunch was a chicken bowl, 650 calories")]
    [InlineData("Friction: editing meals takes too many taps")]
    [InlineData("Bug: pending proposal stayed after confirm")]
    [InlineData("Delete last meal")]
    public async Task Ai_Disabled_Does_Not_Create_Regex_Run_Meal_Capture_Friction_Or_Delete_Proposals(string message)
    {
        await using var db = BuildDbContext();
        var fakeAi = new FakeAiConversationPlanner(new ConversationPlan(
            ConversationResponseType.Unsupported,
            Array.Empty<PlannedCommand>(),
            Array.Empty<string>(),
            0m,
            "AI should not be called"));
        var workflow = BuildWorkflow(db, fakeAi, aiEnabled: false);

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(Guid.NewGuid(), message),
            CancellationToken.None);

        Assert.Null(response.Proposal);
        Assert.Equal(0, await db.CommandProposals.CountAsync());
        Assert.Equal(1, await db.RawInputs.CountAsync());
        Assert.Equal(0, fakeAi.CallCount);
    }

    [Fact]
    public async Task Ai_Proposal_Still_Requires_Confirmation()
    {
        await using var db = BuildDbContext();
        var userId = Guid.NewGuid();
        var payload = JsonSerializer.Serialize(new LogFrictionPayload
        {
            Type = "friction",
            Title = "Editing meals takes too many taps",
            Description = "Editing meals takes too many taps",
            Area = "meals",
            Severity = "medium"
        }, JsonOptions);
        var fakeAi = new FakeAiConversationPlanner(new ConversationPlan(
            ConversationResponseType.ProposeCommands,
            new[]
            {
                new PlannedCommand("log_friction", payload, 0.91m, "AI fallback", "ai_assisted")
            },
            Array.Empty<string>(),
            0.91m,
            "AI fallback"));
        var workflow = BuildWorkflow(db, fakeAi);

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Editing meals takes too many taps"),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);
        Assert.Equal("ai_assisted", response.Proposal!.PlannerSource);
        Assert.Equal(1, await db.CommandProposals.CountAsync());
        Assert.Equal(0, await db.FrictionLogs.CountAsync());

        var result = await workflow.ConfirmProposalAsync(response.Proposal.ProposalId, userId, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(1, await db.FrictionLogs.CountAsync());
        Assert.Equal(CommandProposalStatus.Committed, (await db.CommandProposals.SingleAsync()).Status);
    }

    [Fact]
    public async Task Invalid_Ai_Payload_Is_Rejected_By_Deterministic_Tool()
    {
        await using var db = BuildDbContext();
        var userId = Guid.NewGuid();
        var fakeAi = new FakeAiConversationPlanner(new ConversationPlan(
            ConversationResponseType.ProposeCommands,
            new[]
            {
                new PlannedCommand("log_meal", """{"mealType":"lunch"}""", 0.88m, "AI fallback", "ai_assisted")
            },
            Array.Empty<string>(),
            0.88m,
            "AI fallback"));
        var workflow = BuildWorkflow(db, fakeAi);

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Chicken bowl for lunch"),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);
        var result = await workflow.ConfirmProposalAsync(response.Proposal!.ProposalId, userId, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("Description is required", result.Message);
        Assert.Equal(0, await db.MealLogs.CountAsync());
        Assert.Equal(CommandProposalStatus.Failed, (await db.CommandProposals.SingleAsync()).Status);
    }

    [Fact]
    public void Canonical_Mapper_Builds_Run_Update_And_Preserves_Narrative()
    {
        using var fields = JsonDocument.Parse("""
            {
              "avgHr": 140,
              "maxHr": 154,
              "rpe": 4
            }
            """);
        var mapper = new CanonicalProposalMapper(new CapabilityRegistry());

        var planned = mapper.TryMap(new CanonicalProposal(
            CapabilityIds.UpdateEntry,
            "run",
            fields.RootElement,
            "Speed was 4.5 mph for most of the run, then 5.4 mph for the last 0.25 miles.",
            new[] { "Last part HR around 154." },
            Array.Empty<string>(),
            0.92m,
            "ai_assisted"));

        Assert.NotNull(planned);
        Assert.Equal("update_entry", planned!.ToolName);
        Assert.Equal("ai_assisted", planned.Source);
        Assert.NotNull(planned.CanonicalProposalJson);
        var payload = JsonSerializer.Deserialize<UpdateEntryPayload>(planned.PayloadJson, JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal("run", payload!.EntryType);
        Assert.Equal(140, payload.AvgHr);
        Assert.Equal(154, payload.MaxHr);
        Assert.Equal(4, payload.Rpe);
        Assert.Contains("4.5 mph", payload.Notes);
        Assert.Contains("Last part HR", payload.Notes);
    }

    [Fact]
    public void Canonical_Mapper_Cleans_Messy_Grammar_In_Narrative()
    {
        using var fields = JsonDocument.Parse("""
            {
              "entryType": "note"
            }
            """);
        var mapper = new CanonicalProposalMapper(new CapabilityRegistry());

        var planned = mapper.TryMap(new CanonicalProposal(
            CapabilityIds.LogCapture,
            "note",
            fields.RootElement,
            "Felt unusually tired after lunch, but the run felt fine later.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            0.86m,
            "ai_assisted"));

        Assert.NotNull(planned);
        var payload = JsonSerializer.Deserialize<LogCapturePayload>(planned!.PayloadJson, JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal("note", payload!.EntryType);
        Assert.Contains("unusually tired", payload.Details);
        Assert.DoesNotContain("uhhh", payload.Details, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Canonical_Mapper_Preserves_Unmapped_Fragments()
    {
        using var fields = JsonDocument.Parse("""
            {
              "entryType": "run",
              "rpe": 4
            }
            """);
        var mapper = new CanonicalProposalMapper(new CapabilityRegistry());

        var planned = mapper.TryMap(new CanonicalProposal(
            CapabilityIds.UpdateEntry,
            "run",
            fields.RootElement,
            "Update the last run.",
            new[] { "Shoes felt slippery on wet pavement.", "Left calf felt tight near the end." },
            Array.Empty<string>(),
            0.88m,
            "ai_assisted"));

        Assert.NotNull(planned);
        var payload = JsonSerializer.Deserialize<UpdateEntryPayload>(planned!.PayloadJson, JsonOptions);
        Assert.NotNull(payload);
        Assert.Contains("Shoes felt slippery", payload!.Notes);
        Assert.Contains("Left calf felt tight", payload.Notes);
    }

    [Fact]
    public void Canonical_Run_Update_Maps_Structured_Distance_And_Preserves_Narrative()
    {
        const string userPhrase = "Update last run - 4.0 miles speed 4.5 mph except final 0.25 miles at 5.4 mph. HR around 140, final part 154. RPE 4.";
        const string narrative = "Maintained 4.5 mph for most of the run, increasing to 5.4 mph during the final 0.25 miles.";
        using var fields = JsonDocument.Parse("""
            {
              "entryType": "run",
              "distanceMi": 4.0,
              "avgHr": 140,
              "maxHr": 154,
              "rpe": 4
            }
            """);
        var mapper = new CanonicalProposalMapper(new CapabilityRegistry());

        var planned = mapper.TryMap(new CanonicalProposal(
            CapabilityIds.UpdateEntry,
            "run",
            fields.RootElement,
            narrative,
            Array.Empty<string>(),
            Array.Empty<string>(),
            0.93m,
            "ai_assisted"));

        Assert.NotNull(planned);
        var payload = JsonSerializer.Deserialize<UpdateEntryPayload>(planned!.PayloadJson, JsonOptions);
        Assert.NotNull(payload);
        Assert.Contains("4.0 miles speed 4.5", userPhrase);
        Assert.Equal("run", payload!.EntryType);
        Assert.Equal(4.0m, payload.DistanceMi);
        Assert.Equal(140, payload.AvgHr);
        Assert.Equal(154, payload.MaxHr);
        Assert.Equal(4, payload.Rpe);
        Assert.Equal(narrative, payload.Notes);

        var canonical = JsonSerializer.Deserialize<CanonicalProposal>(planned.CanonicalProposalJson!, JsonOptions);
        Assert.NotNull(canonical);
        Assert.Empty(canonical!.UnmappedInformation);
    }

    [Fact]
    public void Canonical_Run_Update_Does_Not_Infer_Distance_From_Notes_Or_Details()
    {
        const string rawFragment = "- 4.0 miles speed 4.5 mph except final 0.25 miles at 5.4 mph. HR around 140, final part 154. RPE 4.";
        using var fields = JsonDocument.Parse($$"""
            {
              "entryType": "run",
              "distanceMi": null,
              "avgHr": 140,
              "maxHr": 154,
              "rpe": 4,
              "notes": {{JsonSerializer.Serialize(rawFragment)}},
              "details": {{JsonSerializer.Serialize(rawFragment)}}
            }
            """);
        var mapper = new CanonicalProposalMapper(new CapabilityRegistry());

        var planned = mapper.TryMap(new CanonicalProposal(
            CapabilityIds.UpdateEntry,
            "run",
            fields.RootElement,
            null,
            Array.Empty<string>(),
            Array.Empty<string>(),
            0.93m,
            "ai_assisted"));

        Assert.NotNull(planned);
        var payload = JsonSerializer.Deserialize<UpdateEntryPayload>(planned!.PayloadJson, JsonOptions);
        Assert.NotNull(payload);
        Assert.Null(payload!.DistanceMi);
        Assert.Equal(140, payload.AvgHr);
        Assert.Equal(154, payload.MaxHr);
        Assert.Equal(4, payload.Rpe);
        Assert.Equal(rawFragment, payload.Notes);
    }

    [Fact]
    public async Task Ai_Can_Update_Last_Run_With_Notes_Hr_And_Rpe()
    {
        await using var db = BuildDbContext();
        var userId = Guid.NewGuid();
        var run = new RunLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            DistanceM = 8047,
            DurationS = 3300,
            EnteredDistance = 5m,
            EnteredDistanceUnit = "mi",
            EnteredDuration = "55 minutes",
            StartedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-30),
            Source = "chat",
            InferredFrom = "test",
            CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-30)
        };
        db.RunLogs.Add(run);
        await db.SaveChangesAsync();

        var payload = JsonSerializer.Serialize(new UpdateEntryPayload
        {
            EntryType = "run",
            Notes = "speed 4.5 miles all but last 0.25 miles where it was 5.4 mph. HR was around 140 last part ~154. RPE 4.",
            AvgHr = 140,
            MaxHr = 154,
            Rpe = 4
        }, JsonOptions);
        var fakeAi = new FakeAiConversationPlanner(new ConversationPlan(
            ConversationResponseType.ProposeCommands,
            new[]
            {
                new PlannedCommand("update_entry", payload, 0.92m, "AI fallback", "ai_assisted")
            },
            Array.Empty<string>(),
            0.92m,
            "AI fallback"));
        var workflow = BuildWorkflow(db, fakeAi);

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(
                userId,
                "Update last run with notes - speed 4.5 miles all but last 0.25 miles where it was 5.4 mph. HR was around 140 last part ~154. RPE 4."),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);
        Assert.Equal("update_entry", response.Proposal!.ToolName);
        Assert.Equal("ai_assisted", response.Proposal.PlannerSource);
        Assert.Equal(1, fakeAi.CallCount);
        Assert.Null(run.Notes);

        var result = await workflow.ConfirmProposalAsync(response.Proposal.ProposalId, userId, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(8047, run.DistanceM);
        Assert.Contains("speed 4.5 miles", run.Notes);
        Assert.Equal(140, run.AvgHr);
        Assert.Equal(154, run.MaxHr);
        Assert.Equal(4, run.Rpe);
    }

    [Fact]
    public async Task Invalid_Canonical_Structured_Field_Is_Rejected_By_Deterministic_Tool()
    {
        await using var db = BuildDbContext();
        var userId = Guid.NewGuid();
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

        using var fields = JsonDocument.Parse("""
            {
              "entryType": "run",
              "avgHr": 999
            }
            """);
        var planned = new CanonicalProposalMapper(new CapabilityRegistry()).TryMap(new CanonicalProposal(
            CapabilityIds.UpdateEntry,
            "run",
            fields.RootElement,
            "Average HR was impossibly high.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            0.90m,
            "ai_assisted"));
        Assert.NotNull(planned);
        var workflow = BuildWorkflow(db, new FakeAiConversationPlanner(new ConversationPlan(
            ConversationResponseType.ProposeCommands,
            new[] { planned! },
            Array.Empty<string>(),
            0.90m,
            "AI fallback")));

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Update last run average HR 999"),
            CancellationToken.None);
        Assert.NotNull(response.Proposal);

        var result = await workflow.ConfirmProposalAsync(response.Proposal!.ProposalId, userId, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(CommandProposalStatus.Failed, (await db.CommandProposals.SingleAsync()).Status);
        Assert.Null((await db.RunLogs.SingleAsync()).AvgHr);
    }

    private static ChatWorkflowService BuildWorkflow(CoachDbContext db, IAiConversationPlanner aiPlanner, bool aiEnabled = true)
    {
        var planner = BuildCompositePlanner(aiPlanner, aiEnabled);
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

    private static IConversationPlanner BuildCompositePlanner(IAiConversationPlanner aiPlanner, bool aiEnabled = true)
    {
        var options = Options.Create(new AiPlanningOptions
        {
            Enabled = aiEnabled,
            MinimumConfidenceThreshold = 0.75m,
            RuleBasedMinimumConfidence = 0.75m
        });

        return new CompositeConversationPlanner(aiPlanner, options);
    }

    private static CoachDbContext BuildDbContext()
    {
        var options = new DbContextOptionsBuilder<CoachDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new CoachDbContext(options);
    }

    private sealed class FakeAiConversationPlanner : IAiConversationPlanner
    {
        private readonly ConversationPlan _plan;

        public FakeAiConversationPlanner(ConversationPlan plan)
        {
            _plan = plan;
        }

        public int CallCount { get; private set; }

        public Task<ConversationPlan> PlanAsync(
            string message,
            DateTimeOffset nowUtc,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(_plan);
        }
    }
}
