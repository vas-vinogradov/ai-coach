using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application.Conversation;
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

    public ChatWorkflowService(
        IConversationPlanner conversationPlanner,
        IDomainToolRegistry toolRegistry,
        CoachDbContext db)
    {
        _conversationPlanner = conversationPlanner;
        _toolRegistry = toolRegistry;
        _db = db;
    }

    public async Task<ChatMessageResponse> ProcessChatMessageAsync(ChatMessageRequest request, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var rawInput = new RawInput
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            SourceType = "chat_text",
            RawMessage = request.Message,
            ReceivedAtUtc = now,
            CorrelationId = Guid.NewGuid(),
            CreatedAtUtc = now
        };

        _db.RawInputs.Add(rawInput);

        _db.ChatMessages.Add(new ChatMessage
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            Role = "user",
            Content = request.Message,
            CreatedAtUtc = now
        });

        ProposalResponse? proposalResponse = null;

        var plan = _conversationPlanner.Plan(request.Message, now);

        foreach (var plannedCommand in plan.PlannedCommands)
        {
            var proposal = new CommandProposal
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                RawInputId = rawInput.Id,
                ToolName = plannedCommand.ToolName,
                PayloadJson = plannedCommand.PayloadJson,
                Confidence = plannedCommand.Confidence,
                Status = CommandProposalStatus.Proposed,
                ProposedAtUtc = now
            };

            _db.CommandProposals.Add(proposal);

            proposalResponse = new ProposalResponse(
                proposal.Id,
                proposal.ToolName,
                proposal.PayloadJson,
                proposal.Confidence,
                proposal.Status.ToString());

            break;
        }

        var assistantMessage = proposalResponse is null
            ? "I could not detect a supported action from that message yet."
            : proposalResponse.ToolName switch
            {
                "log_weight" => "I parsed a weight log. Confirm to commit it.",
                "log_run" => "I parsed a run log. Confirm to commit it.",
                "log_meal" => "I parsed a meal log. Confirm to commit it.",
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

        await _db.SaveChangesAsync(cancellationToken);

        return new ChatMessageResponse(assistantMessage, proposalResponse);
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
                x.Confidence,
                x.Status.ToString()))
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
            await _db.SaveChangesAsync(cancellationToken);
            return (false, result.Message);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return (true, result.Message);
    }
}
