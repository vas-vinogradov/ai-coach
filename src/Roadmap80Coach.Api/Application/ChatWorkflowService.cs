using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Application.Reasoning;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Application;

public sealed class ChatWorkflowService
{
    private readonly IConversationPlanner _conversationPlanner;
    private readonly IDomainToolRegistry _toolRegistry;
    private readonly CoachDbContext _db;
    private readonly IRunUpdateReasoningEngine? _runUpdateReasoningEngine;
    private readonly IReasoningObservability? _reasoningObservability;

    public ChatWorkflowService(
        IConversationPlanner conversationPlanner,
        IDomainToolRegistry toolRegistry,
        CoachDbContext db,
        IRunUpdateReasoningEngine? runUpdateReasoningEngine = null,
        IReasoningObservability? reasoningObservability = null)
    {
        _conversationPlanner = conversationPlanner;
        _toolRegistry = toolRegistry;
        _db = db;
        _runUpdateReasoningEngine = runUpdateReasoningEngine;
        _reasoningObservability = reasoningObservability;
    }

    public async Task<ChatMessageResponse> ProcessChatMessageAsync(ChatMessageRequest request, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var origin = DataOrigins.Normalize(request.Origin);
        var rawInput = new RawInput
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            SourceType = "chat_text",
            RawMessage = request.Message,
            Origin = origin,
            ReceivedAtUtc = now,
            CorrelationId = Guid.NewGuid(),
            CreatedAtUtc = now
        };

        _db.RawInputs.Add(rawInput);
        var session = _reasoningObservability?.StartSession(request.UserId, rawInput, now);
        _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
            "Evidence",
            "evidence.chat_text",
            request.Message,
            $"Stored raw input {rawInput.Id}.",
            "succeeded"));

        _db.ChatMessages.Add(new ChatMessage
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            Role = "user",
            Content = request.Message,
            CreatedAtUtc = now
        });

        ProposalResponse? proposalResponse = null;
        ConversationPlan? planOverride = null;
        string? assistantMessageOverride = null;

        if (_runUpdateReasoningEngine is not null)
        {
            var continuationResult = await _runUpdateReasoningEngine.TryContinueClarificationAsync(
                rawInput,
                request.UserId,
                now,
                cancellationToken);

            if (continuationResult.Handled)
            {
                proposalResponse = continuationResult.Proposal;
                assistantMessageOverride = continuationResult.AssistantMessage;
                planOverride = new ConversationPlan(
                    proposalResponse is null ? ConversationResponseType.Clarify : ConversationResponseType.ProposeCommands,
                    Array.Empty<PlannedCommand>(),
                    string.IsNullOrWhiteSpace(continuationResult.AssistantMessage)
                        ? Array.Empty<string>()
                        : new[] { continuationResult.AssistantMessage! },
                    proposalResponse?.Confidence ?? 0m,
                    "Continued active clarification.");
            }
        }

        var planningStarted = DateTimeOffset.UtcNow;
        var plan = planOverride ?? _conversationPlanner.Plan(request.Message, now);
        var planningDurationMs = (long)(DateTimeOffset.UtcNow - planningStarted).TotalMilliseconds;
        if (planOverride is null)
        {
            _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
                "AI Extraction",
                "conversation.plan",
                request.Message,
                $"{plan.ResponseType}; plannedCommands={plan.PlannedCommands.Count}; explanation={plan.Explanation}",
                plan.PlannedCommands.Count > 0 ? "succeeded" : plan.ResponseType.ToString().ToLowerInvariant(),
                planningDurationMs,
                ToDiagnosticsJson(plan.Diagnostics),
                LatencyMs: planningDurationMs,
                Confidence: plan.Confidence,
                Error: plan.Diagnostics?.FailureReason));
        }

        foreach (var plannedCommand in proposalResponse is null ? plan.PlannedCommands : Array.Empty<PlannedCommand>())
        {
            if (_runUpdateReasoningEngine is not null)
            {
                var reasoningResult = await _runUpdateReasoningEngine.TryCreateProposalAsync(
                    plannedCommand,
                    rawInput,
                    request.UserId,
                    now,
                    cancellationToken);

                if (reasoningResult.Handled)
                {
                    proposalResponse = reasoningResult.Proposal;
                    if (!string.IsNullOrWhiteSpace(reasoningResult.AssistantMessage))
                    {
                        plan = new ConversationPlan(
                            proposalResponse is null ? ConversationResponseType.Clarify : ConversationResponseType.ProposeCommands,
                            proposalResponse is null ? Array.Empty<PlannedCommand>() : plan.PlannedCommands,
                            proposalResponse is null ? new[] { reasoningResult.AssistantMessage! } : Array.Empty<string>(),
                            plan.Confidence,
                            plan.Explanation,
                            plan.Diagnostics);
                    }

                    break;
                }
            }

            var proposal = new CommandProposal
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                RawInputId = rawInput.Id,
                ToolName = plannedCommand.ToolName,
                PayloadJson = plannedCommand.PayloadJson,
                CanonicalProposalJson = plannedCommand.CanonicalProposalJson,
                Confidence = plannedCommand.Confidence,
                PlannerSource = NormalizePlannerSource(plannedCommand.Source),
                Status = CommandProposalStatus.Proposed,
                ProposedAtUtc = now
            };

            _db.CommandProposals.Add(proposal);
            _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
                "Proposal",
                $"proposal.{proposal.ToolName}",
                plannedCommand.Explanation ?? plannedCommand.ToolName,
                $"Created proposal {proposal.Id}.",
                "proposed",
                Confidence: plannedCommand.Confidence));

            proposalResponse = new ProposalResponse(
                proposal.Id,
                proposal.ToolName,
                proposal.PayloadJson,
                proposal.CanonicalProposalJson,
                proposal.Confidence,
                proposal.PlannerSource,
                proposal.Status.ToString(),
                proposal.ProposedAtUtc,
                proposal.RawInputId);

            break;
        }

        if (proposalResponse is null)
        {
            _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
                "Proposal",
                "proposal.none",
                plan.Explanation ?? request.Message,
                BuildNoProposalMessage(plan),
                plan.ResponseType == ConversationResponseType.Clarify ? "clarifying" : "failed",
                DiagnosticsJson: ToDiagnosticsJson(plan.Diagnostics),
                Confidence: plan.Confidence,
                Error: plan.Diagnostics?.FailureReason));
        }

        var assistantMessage = !string.IsNullOrWhiteSpace(assistantMessageOverride)
            ? assistantMessageOverride!
            : proposalResponse is null
            ? BuildNoProposalMessage(plan)
            : proposalResponse.ToolName switch
            {
                "log_weight" => "I parsed a weight log. Confirm to commit it.",
                "log_run" => "I parsed a run log. Confirm to commit it.",
                "log_meal" => "I parsed a meal log. Confirm to commit it.",
                "log_friction" => "I parsed a friction log. Confirm to commit it.",
                "update_entry" => proposalResponse.PlannerSource == "reasoning_engine"
                    ? "I prepared an update for your last run. Confirm to commit it."
                    : "I parsed an entry update. Confirm to commit it.",
                "delete_entry" => "I parsed an entry delete. Confirm to commit it.",
                _ => "I parsed an action. Confirm to commit it."
            };

        _db.ChatMessages.Add(new ChatMessage
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            Role = "assistant",
            Content = assistantMessage,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        _reasoningObservability?.CompleteSession(
            proposalResponse is null ? "completed_without_proposal" : "awaiting_confirmation",
            proposalResponse?.ProposalId,
            ToDiagnosticsJson(plan.Diagnostics));

        await _db.SaveChangesAsync(cancellationToken);

        return new ChatMessageResponse(assistantMessage, proposalResponse, ToDiagnosticsResponse(plan.Diagnostics));
    }

    private static string BuildNoProposalMessage(ConversationPlan plan)
    {
        if (plan.ResponseType == ConversationResponseType.Clarify && plan.ClarificationQuestions.Count > 0)
        {
            return plan.ClarificationQuestions[0];
        }

        return "I could not detect a supported action from that message yet.";
    }

    private static string NormalizePlannerSource(string? source)
    {
        if (string.Equals(source, "reasoning_engine", StringComparison.OrdinalIgnoreCase))
        {
            return "reasoning_engine";
        }

        return "ai_assisted";
    }

    private static AiDiagnosticsResponse? ToDiagnosticsResponse(AiPlanningDiagnostics? diagnostics)
    {
        return diagnostics is null
            ? null
            : new AiDiagnosticsResponse(
                diagnostics.AiAvailable,
                diagnostics.AiRequestSent,
                diagnostics.AiResponseReceived,
                diagnostics.FallbackUsed,
                diagnostics.FailureReason);
    }

    private static string? ToDiagnosticsJson(AiPlanningDiagnostics? diagnostics)
    {
        return diagnostics is null ? null : System.Text.Json.JsonSerializer.Serialize(diagnostics);
    }

    public async Task<IReadOnlyList<ChatHistoryMessageResponse>> GetRecentMessagesAsync(int limit, CancellationToken cancellationToken)
    {
        var normalizedLimit = Math.Clamp(limit, 1, 500);

        var messages = await _db.ChatMessages
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Take(normalizedLimit)
            .OrderBy(x => x.CreatedAtUtc)
            .ThenBy(x => x.Id)
            .Select(x => new ChatHistoryMessageResponse(
                x.Id,
                x.Role,
                x.Content,
                x.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return messages;
    }

    public async Task<IReadOnlyList<ProposalResponse>> GetPendingProposalsAsync(int limit, CancellationToken cancellationToken)
    {
        var normalizedLimit = Math.Clamp(limit, 1, 100);

        return await _db.CommandProposals
            .AsNoTracking()
            .Where(x => x.Status == CommandProposalStatus.Proposed)
            .OrderByDescending(x => x.ProposedAtUtc)
            .ThenByDescending(x => x.Id)
            .Take(normalizedLimit)
            .Select(x => new ProposalResponse(
                x.Id,
                x.ToolName,
                x.PayloadJson,
                x.CanonicalProposalJson,
                x.Confidence,
                x.PlannerSource,
                x.Status.ToString(),
                x.ProposedAtUtc,
                x.RawInputId))
            .ToListAsync(cancellationToken);
    }

    public async Task<(bool Success, string Message)> RejectProposalAsync(Guid proposalId, Guid userId, CancellationToken cancellationToken)
    {
        var proposal = await _db.CommandProposals.SingleOrDefaultAsync(
            x => x.Id == proposalId && x.UserId == userId,
            cancellationToken);

        if (proposal is null)
        {
            return (false, "Proposal not found.");
        }

        if (proposal.Status != CommandProposalStatus.Proposed)
        {
            return (false, "Proposal is not in proposed state.");
        }

        proposal.Status = CommandProposalStatus.Rejected;
        proposal.DecidedAtUtc = DateTimeOffset.UtcNow;
        await (_reasoningObservability?.MarkProposalDecisionAsync(proposalId, "rejected", cancellationToken) ?? Task.CompletedTask);
        await _db.SaveChangesAsync(cancellationToken);

        return (true, "Proposal rejected.");
    }

    public async Task<(bool Success, string Message)> ConfirmProposalAsync(Guid proposalId, Guid userId, CancellationToken cancellationToken)
    {
        var proposal = await _db.CommandProposals.SingleOrDefaultAsync(
            x => x.Id == proposalId && x.UserId == userId,
            cancellationToken);

        if (proposal is null)
        {
            return (false, "Proposal not found.");
        }

        if (proposal.Status != CommandProposalStatus.Proposed)
        {
            return proposal.Status switch
            {
                CommandProposalStatus.Committed => (false, "Proposal already committed."),
                CommandProposalStatus.Rejected => (false, "Proposal already rejected."),
                CommandProposalStatus.Failed => (false, "Proposal already failed."),
                CommandProposalStatus.Confirmed => (false, "Proposal already confirmed."),
                _ => (false, "Proposal is not in proposed state.")
            };
        }

        var tool = _toolRegistry.Find(proposal.ToolName);
        if (tool is null)
        {
            proposal.Status = CommandProposalStatus.Failed;
            proposal.DecidedAtUtc = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return (false, "No tool registered for proposal.");
        }

        var result = await tool.CommitAsync(proposal, _db, cancellationToken);
        if (!result.Success)
        {
            proposal.Status = CommandProposalStatus.Failed;
            proposal.DecidedAtUtc = DateTimeOffset.UtcNow;
            await (_reasoningObservability?.MarkProposalDecisionAsync(proposalId, "failed", cancellationToken) ?? Task.CompletedTask);
            await _db.SaveChangesAsync(cancellationToken);
            return (false, result.Message);
        }

        await (_reasoningObservability?.MarkProposalDecisionAsync(proposalId, "accepted", cancellationToken) ?? Task.CompletedTask);
        await _db.SaveChangesAsync(cancellationToken);
        return (true, result.Message);
    }
}
