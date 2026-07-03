using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Application.Reasoning;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Domain.Tools;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class ReasoningEngineRunUpdateTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const string HardRunUpdatePhrase = "Update last run - 4.0 miles speed 4.5 mph except final 0.25 miles at 5.4 mph. HR around 140, final part 154. RPE 4.";
    private const string CleanNarrative = "Maintained 4.5 mph for most of the run, increasing to 5.4 mph during the final 0.25 miles.";

    [Fact]
    public async Task Last_Run_Context_Resolver_Resolves_Latest_Non_Deleted_Run()
    {
        await using var db = BuildDbContext();
        var userId = Guid.NewGuid();
        var older = AddRun(db, userId, DateTimeOffset.UtcNow.AddDays(-2));
        var latestDeleted = AddRun(db, userId, DateTimeOffset.UtcNow.AddMinutes(-5), status: "deleted");
        var latestActive = AddRun(db, userId, DateTimeOffset.UtcNow.AddMinutes(-10));
        await db.SaveChangesAsync();

        var resolver = new LastRunContextResolver(db);
        var result = await resolver.ResolveLastRunAsync(userId, CancellationToken.None);

        Assert.Equal("resolved", result.Status);
        Assert.Equal(latestActive.Id, result.RunLogId);
        Assert.DoesNotContain(older.Id, result.CandidateIds);
        Assert.DoesNotContain(latestDeleted.Id, result.CandidateIds);
    }

    [Fact]
    public async Task Missing_Last_Run_Fails_Safely_Without_Update_Proposal()
    {
        await using var db = BuildDbContext();
        var workflow = BuildWorkflow(db, BuildFakeAiPlan(BuildRunUpdatePayload()));

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(Guid.NewGuid(), HardRunUpdatePhrase),
            CancellationToken.None);

        Assert.Null(response.Proposal);
        Assert.Equal(
            "I could not find a previous run to update. Do you want to log this as a new run?",
            response.AssistantMessage);
        var draft = await db.DraftProposals.SingleAsync();
        Assert.Equal("clarifying", draft.Status);
        Assert.Empty(await db.CommandProposals.ToListAsync());
    }

    [Fact]
    public async Task Yes_To_No_Last_Run_Clarification_Converts_Existing_Draft_To_Run_Create_Proposal()
    {
        await using var db = BuildDbContext();
        var userId = Guid.NewGuid();
        var workflow = BuildWorkflow(db, BuildFakeAiPlan(BuildRunUpdatePayload()));

        var first = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, HardRunUpdatePhrase),
            CancellationToken.None);

        Assert.Null(first.Proposal);
        Assert.Contains("Do you want to log this as a new run?", first.AssistantMessage);
        var draftAfterFirstTurn = await db.DraftProposals.SingleAsync();
        Assert.Equal("clarifying", draftAfterFirstTurn.Status);

        var second = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, "Yes"),
            CancellationToken.None);

        Assert.NotNull(second.Proposal);
        Assert.Equal(ToolNames.LogRun, second.Proposal!.ToolName);
        Assert.Equal("reasoning_engine", second.Proposal.PlannerSource);
        Assert.Equal("I converted that into a new run proposal. Confirm to commit it.", second.AssistantMessage);

        var payload = JsonSerializer.Deserialize<LogRunPayload>(second.Proposal.PayloadJson, JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal(6437, payload!.DistanceM);
        Assert.Equal(4.0m, payload.EnteredDistance);
        Assert.Equal("mi", payload.EnteredDistanceUnit);
        Assert.Equal(140, payload.AvgHr);
        Assert.Equal(154, payload.MaxHr);
        Assert.Equal(4, payload.Rpe);
        Assert.Equal(CleanNarrative, payload.Notes);

        var draftAfterSecondTurn = await db.DraftProposals.SingleAsync();
        Assert.Equal(draftAfterFirstTurn.Id, draftAfterSecondTurn.Id);
        Assert.Equal("ready_to_propose", draftAfterSecondTurn.Status);
        Assert.Equal(CapabilityIds.CreateRun, draftAfterSecondTurn.Capability);
        Assert.Equal(second.Proposal.ProposalId, draftAfterSecondTurn.CommandProposalId);
        Assert.Contains("context.last_run.resolve", draftAfterSecondTurn.ReasoningTraceJson);
        Assert.Contains("clarification.ask", draftAfterSecondTurn.ReasoningTraceJson);
        Assert.Contains("clarification.answer", draftAfterSecondTurn.ReasoningTraceJson);
        Assert.Contains("reasoning.run_update_to_run_create", draftAfterSecondTurn.ReasoningTraceJson);

        Assert.Equal(2, await db.RawInputs.CountAsync());
        Assert.Contains(await db.RawInputs.Select(x => x.RawMessage).ToListAsync(), x => x == HardRunUpdatePhrase);
        Assert.Contains(await db.RawInputs.Select(x => x.RawMessage).ToListAsync(), x => x == "Yes");
    }

    [Fact]
    public async Task Ambiguous_Last_Run_Asks_Clarification_Without_Proposal()
    {
        await using var db = BuildDbContext();
        var userId = Guid.NewGuid();
        var occurredAt = DateTimeOffset.UtcNow.AddMinutes(-10);
        AddRun(db, userId, occurredAt);
        AddRun(db, userId, occurredAt);
        await db.SaveChangesAsync();
        var workflow = BuildWorkflow(db, BuildFakeAiPlan(BuildRunUpdatePayload()));

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, HardRunUpdatePhrase),
            CancellationToken.None);

        Assert.Null(response.Proposal);
        Assert.Contains("Which run", response.AssistantMessage, StringComparison.OrdinalIgnoreCase);
        var draft = await db.DraftProposals.SingleAsync();
        Assert.Equal("clarifying", draft.Status);
        Assert.Empty(await db.CommandProposals.ToListAsync());
    }

    [Fact]
    public async Task Hard_Run_Update_Phrase_Creates_Draft_And_Proposal_With_Structured_Fields_Narrative_And_Trace()
    {
        await using var db = BuildDbContext();
        var userId = Guid.NewGuid();
        var run = AddRun(db, userId, DateTimeOffset.UtcNow.AddMinutes(-30));
        await db.SaveChangesAsync();
        var workflow = BuildWorkflow(db, BuildFakeAiPlan(BuildRunUpdatePayload()));

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, HardRunUpdatePhrase),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);
        Assert.Equal(ToolNames.UpdateEntry, response.Proposal!.ToolName);
        Assert.Equal("reasoning_engine", response.Proposal.PlannerSource);

        var payload = JsonSerializer.Deserialize<UpdateEntryPayload>(response.Proposal.PayloadJson, JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal(run.Id, payload!.EntryId);
        Assert.Equal("run", payload.EntryType);
        Assert.Equal(4.0m, payload.DistanceMi);
        Assert.Equal(140, payload.AvgHr);
        Assert.Equal(154, payload.MaxHr);
        Assert.Equal(4, payload.Rpe);
        Assert.Equal(CleanNarrative, payload.Notes);
        Assert.DoesNotContain("\"amount\"", response.Proposal.PayloadJson);
        Assert.DoesNotContain("\"unit\"", response.Proposal.PayloadJson);
        Assert.DoesNotContain("\"weightKg\"", response.Proposal.PayloadJson);
        Assert.DoesNotContain("\"caloriesKcal\"", response.Proposal.PayloadJson);

        var draft = await db.DraftProposals.SingleAsync();
        Assert.Equal("ready_to_propose", draft.Status);
        Assert.Equal(response.Proposal.ProposalId, draft.CommandProposalId);
        Assert.Contains(run.Id.ToString(), draft.ResolvedContextJson);
        Assert.Contains("resolve_context", draft.ReasoningTraceJson);

        Assert.NotNull(response.Proposal.CanonicalProposalJson);
        Assert.Contains("last run", response.Proposal.CanonicalProposalJson);
        Assert.Contains(run.Id.ToString(), response.Proposal.CanonicalProposalJson);
        Assert.Contains("reasoningTrace", response.Proposal.CanonicalProposalJson);
    }

    [Fact]
    public async Task Run_Update_Capability_Target_Last_Run_Routes_Through_Engine_And_Resolves_EntryId()
    {
        await using var db = BuildDbContext();
        var userId = Guid.NewGuid();
        var run = AddRun(db, userId, DateTimeOffset.UtcNow.AddMinutes(-30));
        await db.SaveChangesAsync();
        var hallucinatedEntryId = Guid.NewGuid();
        using var fields = JsonDocument.Parse($$"""
            {
              "entryType": "run",
              "entryId": {{JsonSerializer.Serialize(hallucinatedEntryId)}},
              "distanceMi": 4.0,
              "avgHr": 140,
              "maxHr": 154,
              "rpe": 4,
              "narrative": {{JsonSerializer.Serialize(CleanNarrative)}},
              "notes": null,
              "details": null,
              "amount": 99,
              "unit": "bad-schema-leak"
            }
            """);
        var planned = new CanonicalProposalMapper(new CapabilityRegistry()).TryMap(new CanonicalProposal(
            CapabilityIds.UpdateRun,
            "last run",
            fields.RootElement,
            CleanNarrative,
            Array.Empty<string>(),
            Array.Empty<string>(),
            0.94m,
            "ai_assisted"));
        Assert.NotNull(planned);
        var workflow = BuildWorkflow(db, new ConversationPlan(
            ConversationResponseType.ProposeCommands,
            new[] { planned! },
            Array.Empty<string>(),
            0.94m,
            "AI extracted run.update."));

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, HardRunUpdatePhrase),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);
        Assert.Equal("reasoning_engine", response.Proposal!.PlannerSource);
        var payload = JsonSerializer.Deserialize<UpdateEntryPayload>(response.Proposal.PayloadJson, JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal(run.Id, payload!.EntryId);
        Assert.NotEqual(hallucinatedEntryId, payload.EntryId);
        Assert.Equal(4.0m, payload.DistanceMi);
        Assert.Equal(154, payload.MaxHr);
        Assert.Equal(CleanNarrative, payload.Notes);
        Assert.Null(payload.Details);
        Assert.Null(payload.Amount);
        Assert.Null(payload.Unit);
        Assert.DoesNotContain("\"amount\"", response.Proposal.PayloadJson);
        Assert.DoesNotContain("\"unit\"", response.Proposal.PayloadJson);
        Assert.DoesNotContain(HardRunUpdatePhrase, payload.Notes);
    }

    [Fact]
    public async Task Proposal_Is_Required_Before_Commit_And_Confirm_Updates_Correct_Run()
    {
        await using var db = BuildDbContext();
        var userId = Guid.NewGuid();
        var older = AddRun(db, userId, DateTimeOffset.UtcNow.AddDays(-1), distanceMi: 3m);
        var latest = AddRun(db, userId, DateTimeOffset.UtcNow.AddMinutes(-30), distanceMi: 5m);
        await db.SaveChangesAsync();
        var workflow = BuildWorkflow(db, BuildFakeAiPlan(BuildRunUpdatePayload()));

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(userId, HardRunUpdatePhrase),
            CancellationToken.None);

        Assert.NotNull(response.Proposal);
        Assert.Equal(4828, older.DistanceM);
        Assert.Equal(8047, latest.DistanceM);
        Assert.Null(latest.AvgHr);

        var result = await workflow.ConfirmProposalAsync(response.Proposal!.ProposalId, userId, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(4828, older.DistanceM);
        Assert.Null(older.AvgHr);
        Assert.Equal(6437, latest.DistanceM);
        Assert.Equal(140, latest.AvgHr);
        Assert.Equal(154, latest.MaxHr);
        Assert.Equal(4, latest.Rpe);
        Assert.Contains("Maintained 4.5 mph", latest.Notes);
        Assert.Equal(CommandProposalStatus.Committed, (await db.CommandProposals.SingleAsync()).Status);
    }

    private static ConversationPlan BuildFakeAiPlan(UpdateEntryPayload payload)
    {
        return new ConversationPlan(
            ConversationResponseType.ProposeCommands,
            new[]
            {
                new PlannedCommand(
                    ToolNames.UpdateEntry,
                    JsonSerializer.Serialize(payload, JsonOptions),
                    0.94m,
                    "AI extracted run update.",
                    "ai_assisted",
                    null)
            },
            Array.Empty<string>(),
            0.94m,
            "AI extracted one run update.");
    }

    private static UpdateEntryPayload BuildRunUpdatePayload()
    {
        return new UpdateEntryPayload
        {
            EntryType = "run",
            DistanceMi = 4.0m,
            AvgHr = 140,
            MaxHr = 154,
            Rpe = 4,
            Notes = CleanNarrative
        };
    }

    private static RunLog AddRun(
        CoachDbContext db,
        Guid userId,
        DateTimeOffset occurredAt,
        string status = "active",
        decimal distanceMi = 5m)
    {
        var run = new RunLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            DistanceM = (int)decimal.Round(distanceMi * 1609.344m, MidpointRounding.AwayFromZero),
            DurationS = 3300,
            EnteredDistance = distanceMi,
            EnteredDistanceUnit = "mi",
            EnteredDuration = "55 minutes",
            StartedAtUtc = occurredAt,
            Source = "chat",
            Status = status,
            InferredFrom = "test",
            CreatedAtUtc = occurredAt
        };
        db.RunLogs.Add(run);
        return run;
    }

    private static ChatWorkflowService BuildWorkflow(CoachDbContext db, ConversationPlan aiPlan)
    {
        var fakeAi = new FakeAiConversationPlanner(aiPlan);
        var planner = BuildCompositePlanner(fakeAi);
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
        var engine = new RunUpdateReasoningEngine(db, new LastRunContextResolver(db));
        return new ChatWorkflowService(planner, registry, db, engine);
    }

    private static IConversationPlanner BuildCompositePlanner(IAiConversationPlanner aiPlanner)
    {
        var options = Options.Create(new AiPlanningOptions
        {
            Enabled = true,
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

        public Task<ConversationPlan> PlanAsync(string message, DateTimeOffset nowUtc, CancellationToken cancellationToken)
        {
            return Task.FromResult(_plan);
        }
    }
}
