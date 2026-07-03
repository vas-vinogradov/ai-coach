using Microsoft.Extensions.Options;

namespace Roadmap80Coach.Api.Application.Conversation;

public sealed class CompositeConversationPlanner : IConversationPlanner
{
    private readonly IAiConversationPlanner _aiPlanner;
    private readonly AiPlanningOptions _options;
    private const string AiUnavailableMessage = "AI interpretation is unavailable, so I saved your message as evidence but did not create a proposal.";

    public CompositeConversationPlanner(
        IAiConversationPlanner aiPlanner,
        IOptions<AiPlanningOptions> options)
    {
        _aiPlanner = aiPlanner;
        _options = options.Value;
    }

    public ConversationPlan Plan(string message, DateTimeOffset nowUtc)
    {
        if (!_options.Enabled)
        {
            return AiUnavailable("AI planning is disabled.");
        }

        try
        {
            return _aiPlanner.PlanAsync(message, nowUtc, CancellationToken.None).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            return new ConversationPlan(
                ConversationResponseType.Clarify,
                Array.Empty<PlannedCommand>(),
                new[] { AiUnavailableMessage },
                0m,
                $"AI canonical planning failed: {ex.Message}",
                new AiPlanningDiagnostics(
                    AiAvailable: true,
                    AiRequestSent: false,
                    AiResponseReceived: false,
                    FallbackUsed: false,
                    FailureReason: ex.Message));
        }
    }

    private static ConversationPlan AiUnavailable(string failureReason)
    {
        return new ConversationPlan(
            ConversationResponseType.Clarify,
            Array.Empty<PlannedCommand>(),
            new[] { AiUnavailableMessage },
            0m,
            failureReason,
            new AiPlanningDiagnostics(
                AiAvailable: false,
                AiRequestSent: false,
                AiResponseReceived: false,
                FallbackUsed: false,
                FailureReason: failureReason));
    }
}
