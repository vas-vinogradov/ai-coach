using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Application.Reasoning;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class ReasoningObservabilityTests
{
    [Fact]
    public async Task Chat_Creates_Reasoning_Session_And_Trace_Events()
    {
        await using var db = BuildDbContext();
        var planner = new FakePlanner(new ConversationPlan(
            ConversationResponseType.Clarify,
            Array.Empty<PlannedCommand>(),
            new[] { "Need more detail." },
            0.25m,
            "Fake low confidence.",
            new AiPlanningDiagnostics(true, true, true, false, "low confidence")));
        var registry = new DomainToolRegistry(Array.Empty<IDomainTool>());
        var observability = new ReasoningObservabilityService(db);
        var workflow = new ChatWorkflowService(planner, registry, db, reasoningObservability: observability);

        var response = await workflow.ProcessChatMessageAsync(
            new ChatMessageRequest(Guid.NewGuid(), "Weight 93.7 kg", "codex_test"),
            CancellationToken.None);

        Assert.Null(response.Proposal);
        var session = await db.ReasoningSessions.SingleAsync();
        Assert.Equal("completed_without_proposal", session.Status);
        Assert.Equal(1, await db.ReasoningTraceEvents.CountAsync(x => x.Stage == "Evidence"));
        Assert.Equal(1, await db.ReasoningTraceEvents.CountAsync(x => x.Stage == "AI Extraction"));
        Assert.Equal(1, await db.ReasoningTraceEvents.CountAsync(x => x.Stage == "Proposal"));
        Assert.False(session.ProposalDecision is "accepted" or "rejected");
    }

    private static CoachDbContext BuildDbContext()
    {
        var options = new DbContextOptionsBuilder<CoachDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new CoachDbContext(options);
    }

    private sealed class FakePlanner : IConversationPlanner
    {
        private readonly ConversationPlan _plan;

        public FakePlanner(ConversationPlan plan)
        {
            _plan = plan;
        }

        public ConversationPlan Plan(string message, DateTimeOffset nowUtc)
        {
            return _plan;
        }
    }
}
