using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Domain.Tools;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Application.Reasoning;

public interface IRunUpdateReasoningEngine
{
    Task<ReasoningEngineResult> TryCreateProposalAsync(
        PlannedCommand plannedCommand,
        RawInput rawInput,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken);

    Task<ReasoningEngineResult> TryContinueClarificationAsync(
        RawInput rawInput,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken);
}

public sealed class RunUpdateReasoningEngine : IRunUpdateReasoningEngine
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private readonly CoachDbContext _db;
    private readonly ILastRunContextResolver _contextResolver;
    private readonly IReasoningObservability? _reasoningObservability;

    public RunUpdateReasoningEngine(
        CoachDbContext db,
        ILastRunContextResolver contextResolver,
        IReasoningObservability? reasoningObservability = null)
    {
        _db = db;
        _contextResolver = contextResolver;
        _reasoningObservability = reasoningObservability;
    }

    public async Task<ReasoningEngineResult> TryCreateProposalAsync(
        PlannedCommand plannedCommand,
        RawInput rawInput,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        if (!IsRunUpdateCandidate(plannedCommand, out var payload))
        {
            return new ReasoningEngineResult(false, null, null);
        }

        var draft = new DraftProposal
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RawInputId = rawInput.Id,
            Capability = CapabilityIds.UpdateEntry,
            Target = "run",
            Status = "analyzing",
            StructuredFieldsJson = JsonSerializer.Serialize(payload, JsonOptions),
            Narrative = FirstNonBlank(payload.Notes, payload.Details),
            ReasoningTraceJson = "[]",
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };
        var memory = new WorkingMemory(rawInput, draft);
        _db.DraftProposals.Add(draft);

        AddTrace(
            memory,
            "analyze",
            "ai.run_update.extract",
            "AI-produced planned command for update_entry/run.",
            "Draft initialized from AI structured fields and narrative.",
            "succeeded",
            plannedCommand.Confidence,
            Array.Empty<string>());
        _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
            "AI Patch Analysis",
            "ai.run_update.extract",
            "AI-produced planned command for update_entry/run.",
            "Draft initialized from AI structured fields and narrative.",
            "succeeded",
            Confidence: plannedCommand.Confidence));

        var resolvedContext = await ResolveLastRunAsync(memory, userId, cancellationToken);
        if (resolvedContext.Status == "missing")
        {
            AddTrace(
                memory,
                "clarify",
                "clarification.ask",
                "No last run was found for run.update.",
                "Asked whether to log the original evidence as a new run.",
                "clarifying",
                null,
                new[] { "I could not find a previous run to update. Do you want to log this as a new run?" });
            _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
                "Clarification",
                "clarification.ask",
                "No last run was found for run.update.",
                "Asked whether to log the original evidence as a new run.",
                "clarifying"));
            return FinishWithoutProposal(memory, "clarifying", "I could not find a previous run to update. Do you want to log this as a new run?");
        }

        if (resolvedContext.Status == "ambiguous")
        {
            return FinishWithoutProposal(memory, "clarifying", "I found more than one possible last run. Which run should I update?");
        }

        payload.EntryId = resolvedContext.RunLogId;
        draft.StructuredFieldsJson = JsonSerializer.Serialize(payload, JsonOptions);
        draft.ResolvedContextJson = JsonSerializer.Serialize(resolvedContext, JsonOptions);

        var completion = Complete(payload);
        draft.CompletionDiagnosticsJson = JsonSerializer.Serialize(completion, JsonOptions);
        AddTrace(
            memory,
            "complete",
            "deterministic.run_update.complete",
            "Resolved last run and AI structured fields.",
            $"Attached resolved run id {resolvedContext.RunLogId}.",
            completion.UnsafeToSaveReasons.Count == 0 ? "succeeded" : "failed",
            null,
            completion.UnsafeToSaveReasons);
        _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
            "Completion",
            "deterministic.run_update.complete",
            "Resolved last run and AI structured fields.",
            $"Attached resolved run id {resolvedContext.RunLogId}.",
            completion.UnsafeToSaveReasons.Count == 0 ? "succeeded" : "failed",
            DiagnosticsJson: JsonSerializer.Serialize(completion, JsonOptions),
            Error: completion.UnsafeToSaveReasons.FirstOrDefault()));

        var validation = Validate(payload, completion);
        draft.ValidationResultJson = JsonSerializer.Serialize(validation, JsonOptions);
        AddTrace(
            memory,
            "validate",
            "deterministic.run_update.validate",
            "Completed run update payload.",
            validation.CanPropose ? "Draft is ready to propose." : "Draft is not safe to propose.",
            validation.Outcome,
            null,
            validation.Errors);
        _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
            "Validation",
            "deterministic.run_update.validate",
            "Completed run update payload.",
            validation.CanPropose ? "Draft is ready to propose." : "Draft is not safe to propose.",
            validation.Outcome,
            DiagnosticsJson: JsonSerializer.Serialize(validation, JsonOptions),
            Error: validation.Errors.FirstOrDefault()));

        if (!validation.CanPropose)
        {
            return FinishWithoutProposal(memory, "failed", "I could not safely prepare that run update.");
        }

        var proposalJson = BuildReasoningProposalJson(plannedCommand, payload, resolvedContext, memory.Trace);
        var proposal = new CommandProposal
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RawInputId = rawInput.Id,
            ToolName = ToolNames.UpdateEntry,
            PayloadJson = JsonSerializer.Serialize(payload, JsonOptions),
            CanonicalProposalJson = proposalJson,
            Confidence = plannedCommand.Confidence,
            PlannerSource = "reasoning_engine",
            Status = CommandProposalStatus.Proposed,
            ProposedAtUtc = nowUtc
        };

        _db.CommandProposals.Add(proposal);
        _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
            "Proposal",
            "proposal.update_entry",
            "Validated run update draft.",
            $"Created reasoning-engine proposal {proposal.Id}.",
            "proposed",
            Confidence: plannedCommand.Confidence));
        draft.CommandProposalId = proposal.Id;
        draft.Status = "ready_to_propose";
        draft.IterationCount = memory.IterationCount;
        draft.ReasoningTraceJson = JsonSerializer.Serialize(memory.Trace, JsonOptions);
        draft.UpdatedAtUtc = DateTimeOffset.UtcNow;

        return new ReasoningEngineResult(
            true,
            "I prepared an update for your last run. Confirm to commit it.",
            new ProposalResponse(
                proposal.Id,
                proposal.ToolName,
                proposal.PayloadJson,
                proposal.CanonicalProposalJson,
                proposal.Confidence,
                proposal.PlannerSource,
                proposal.Status.ToString(),
                proposal.ProposedAtUtc,
                proposal.RawInputId));
    }

    public async Task<ReasoningEngineResult> TryContinueClarificationAsync(
        RawInput rawInput,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        var draft = await _db.DraftProposals
            .Where(x => x.UserId == userId
                && x.Status == "clarifying"
                && x.CommandProposalId == null
                && x.Capability == CapabilityIds.UpdateEntry
                && x.Target == "run")
            .OrderByDescending(x => x.UpdatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (draft is null || !IsAffirmative(rawInput.RawMessage) && !IsNegative(rawInput.RawMessage))
        {
            return new ReasoningEngineResult(false, null, null);
        }

        var trace = DeserializeTrace(draft.ReasoningTraceJson);
        var memory = new WorkingMemory(rawInput, draft);
        memory.Trace.AddRange(trace);
        memory.IterationCount = trace.Count;

        AddTrace(
            memory,
            "clarify_answer",
            "clarification.answer",
            rawInput.RawMessage,
            IsAffirmative(rawInput.RawMessage) ? "User answered yes." : "User answered no.",
            "succeeded",
            null,
            new[] { $"answerRawInputId:{rawInput.Id}" });
        _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
            "Clarification",
            "clarification.answer",
            rawInput.RawMessage,
            IsAffirmative(rawInput.RawMessage) ? "User answered yes." : "User answered no.",
            "succeeded"));

        if (IsNegative(rawInput.RawMessage))
        {
            draft.Status = "rejected";
            draft.IterationCount = memory.IterationCount;
            draft.ReasoningTraceJson = JsonSerializer.Serialize(memory.Trace, JsonOptions);
            draft.UpdatedAtUtc = DateTimeOffset.UtcNow;
            return new ReasoningEngineResult(true, "Okay, I saved your answer and did not create a proposal.", null);
        }

        UpdateEntryPayload? updatePayload;
        try
        {
            updatePayload = JsonSerializer.Deserialize<UpdateEntryPayload>(draft.StructuredFieldsJson, JsonOptions);
        }
        catch (JsonException)
        {
            updatePayload = null;
        }

        if (updatePayload is null)
        {
            draft.Status = "failed";
            draft.UpdatedAtUtc = DateTimeOffset.UtcNow;
            return new ReasoningEngineResult(true, "I could not convert the previous run update into a new run proposal.", null);
        }

        var runPayload = BuildRunCreatePayload(updatePayload, nowUtc);
        AddTrace(
            memory,
            "convert",
            "reasoning.run_update_to_run_create",
            "Original run.update evidence plus yes clarification.",
            "Converted to run.create proposal.",
            "succeeded",
            null,
            Array.Empty<string>());
        _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
            "Proposal",
            "reasoning.run_update_to_run_create",
            "Original run.update evidence plus yes clarification.",
            "Converted to run.create proposal.",
            "proposed"));

        var proposal = new CommandProposal
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RawInputId = draft.RawInputId,
            ToolName = ToolNames.LogRun,
            PayloadJson = JsonSerializer.Serialize(runPayload, JsonOptions),
            CanonicalProposalJson = BuildRunCreateProposalJson(runPayload, memory.Trace, rawInput.Id),
            Confidence = 0.80m,
            PlannerSource = "reasoning_engine",
            Status = CommandProposalStatus.Proposed,
            ProposedAtUtc = nowUtc
        };

        _db.CommandProposals.Add(proposal);
        draft.Capability = CapabilityIds.CreateRun;
        draft.Target = "new run";
        draft.CommandProposalId = proposal.Id;
        draft.Status = "ready_to_propose";
        draft.StructuredFieldsJson = JsonSerializer.Serialize(runPayload, JsonOptions);
        draft.IterationCount = memory.IterationCount;
        draft.ReasoningTraceJson = JsonSerializer.Serialize(memory.Trace, JsonOptions);
        draft.UpdatedAtUtc = DateTimeOffset.UtcNow;

        return new ReasoningEngineResult(
            true,
            "I converted that into a new run proposal. Confirm to commit it.",
            new ProposalResponse(
                proposal.Id,
                proposal.ToolName,
                proposal.PayloadJson,
                proposal.CanonicalProposalJson,
                proposal.Confidence,
                proposal.PlannerSource,
                proposal.Status.ToString(),
                proposal.ProposedAtUtc,
                proposal.RawInputId));
    }

    private async Task<ResolvedRunContext> ResolveLastRunAsync(WorkingMemory memory, Guid userId, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var resolvedContext = await _contextResolver.ResolveLastRunAsync(userId, cancellationToken);
        stopwatch.Stop();

        memory.ResolvedContext = resolvedContext;
        AddTrace(
            memory,
            "resolve_context",
            "context.last_run.resolve",
            "Reference intent: last run.",
            resolvedContext.Status == "resolved"
                ? $"Resolved last run to {resolvedContext.RunLogId}."
                : $"Last run resolution status: {resolvedContext.Status}.",
            resolvedContext.Status,
            resolvedContext.Confidence,
            resolvedContext.CandidateIds.Select(x => $"candidate:{x}").ToArray(),
            stopwatch.ElapsedMilliseconds);
        _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
            "Context Resolution",
            "context.last_run.resolve",
            "Reference intent: last run.",
            resolvedContext.Status == "resolved"
                ? $"Resolved last run to {resolvedContext.RunLogId}."
                : $"Last run resolution status: {resolvedContext.Status}.",
            resolvedContext.Status,
            stopwatch.ElapsedMilliseconds,
            DiagnosticsJson: JsonSerializer.Serialize(resolvedContext, JsonOptions),
            Confidence: resolvedContext.Confidence));

        return resolvedContext;
    }

    private ReasoningEngineResult FinishWithoutProposal(WorkingMemory memory, string status, string assistantMessage)
    {
        memory.CurrentDraft.Status = status;
        memory.CurrentDraft.IterationCount = memory.IterationCount;
        memory.CurrentDraft.ResolvedContextJson = memory.ResolvedContext is null
            ? memory.CurrentDraft.ResolvedContextJson
            : JsonSerializer.Serialize(memory.ResolvedContext, JsonOptions);
        memory.CurrentDraft.ReasoningTraceJson = JsonSerializer.Serialize(memory.Trace, JsonOptions);
        memory.CurrentDraft.UpdatedAtUtc = DateTimeOffset.UtcNow;
        return new ReasoningEngineResult(true, assistantMessage, null);
    }

    private static LogRunPayload BuildRunCreatePayload(UpdateEntryPayload updatePayload, DateTimeOffset nowUtc)
    {
        var distanceMi = updatePayload.DistanceMi ?? 0m;
        return new LogRunPayload
        {
            DistanceM = distanceMi > 0 ? (int)decimal.Round(distanceMi * 1609.344m, MidpointRounding.AwayFromZero) : 0,
            DurationS = 0,
            EnteredDistance = distanceMi,
            EnteredDistanceUnit = "mi",
            EnteredDuration = string.Empty,
            StartedAtUtc = nowUtc,
            AvgHr = updatePayload.AvgHr,
            MaxHr = updatePayload.MaxHr,
            Rpe = updatePayload.Rpe,
            Notes = FirstNonBlank(updatePayload.Notes, updatePayload.Details),
            Source = "chat",
            InferredFrom = "reasoning_engine_clarification",
            Confidence = 0.80m
        };
    }

    private static string BuildRunCreateProposalJson(
        LogRunPayload payload,
        IReadOnlyList<ReasoningTraceEvent> trace,
        Guid answerRawInputId)
    {
        var proposal = new
        {
            capability = CapabilityIds.CreateRun,
            target = "new run",
            structuredFields = payload,
            narrative = payload.Notes,
            clarificationAnswerRawInputId = answerRawInputId,
            unmappedInformation = Array.Empty<string>(),
            clarificationQuestions = Array.Empty<string>(),
            confidence = payload.Confidence,
            plannerSource = "reasoning_engine",
            reasoningTrace = trace
        };

        return JsonSerializer.Serialize(proposal, JsonOptions);
    }

    private static List<ReasoningTraceEvent> DeserializeTrace(string? traceJson)
    {
        if (string.IsNullOrWhiteSpace(traceJson))
        {
            return new List<ReasoningTraceEvent>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<ReasoningTraceEvent>>(traceJson, JsonOptions) ?? new List<ReasoningTraceEvent>();
        }
        catch (JsonException)
        {
            return new List<ReasoningTraceEvent>();
        }
    }

    private static bool IsAffirmative(string value)
    {
        var normalized = value.Trim().ToLowerInvariant();
        return normalized is "yes" or "y" or "yeah" or "yep" or "sure" or "ok" or "okay";
    }

    private static bool IsNegative(string value)
    {
        var normalized = value.Trim().ToLowerInvariant();
        return normalized is "no" or "n" or "nope" or "cancel";
    }

    private static bool IsRunUpdateCandidate(PlannedCommand plannedCommand, out UpdateEntryPayload payload)
    {
        payload = new UpdateEntryPayload();
        if (!string.Equals(plannedCommand.ToolName, ToolNames.UpdateEntry, StringComparison.Ordinal)
            || !string.Equals(plannedCommand.Source, "ai_assisted", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        UpdateEntryPayload? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<UpdateEntryPayload>(plannedCommand.PayloadJson, JsonOptions);
        }
        catch (JsonException)
        {
            return false;
        }

        var target = ExtractCanonicalString(plannedCommand.CanonicalProposalJson, "target");
        var capability = ExtractCanonicalString(plannedCommand.CanonicalProposalJson, "capability");
        var isLastRunTarget = IsLastRunTarget(target);
        var isRunUpdateCapability = string.Equals(capability, CapabilityIds.UpdateRun, StringComparison.Ordinal)
            || string.Equals(capability, CapabilityIds.UpdateEntry, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(capability);

        if (parsed is null
            || !isRunUpdateCapability
            || !string.Equals(parsed.EntryType, "run", StringComparison.OrdinalIgnoreCase)
            || (parsed.EntryId is not null && !isLastRunTarget))
        {
            return false;
        }

        if (isLastRunTarget)
        {
            parsed.EntryId = null;
        }

        payload = SanitizeRunUpdatePayload(parsed);
        return true;
    }

    private static UpdateEntryPayload SanitizeRunUpdatePayload(UpdateEntryPayload payload)
    {
        return new UpdateEntryPayload
        {
            EntryType = "run",
            EntryId = payload.EntryId,
            DistanceMi = payload.DistanceMi,
            AvgHr = payload.AvgHr,
            MaxHr = payload.MaxHr,
            Rpe = payload.Rpe,
            Notes = FirstNonBlank(payload.Notes, payload.Details),
            Details = string.IsNullOrWhiteSpace(payload.Notes) ? payload.Details : null
        };
    }

    private static bool IsLastRunTarget(string? target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return true;
        }

        return target.Trim().Equals("last run", StringComparison.OrdinalIgnoreCase)
            || target.Trim().Equals("run", StringComparison.OrdinalIgnoreCase);
    }

    private static string? ExtractCanonicalString(string? canonicalProposalJson, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(canonicalProposalJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(canonicalProposalJson);
            return document.RootElement.TryGetProperty(propertyName, out var property)
                && property.ValueKind == JsonValueKind.String
                ? property.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static CompletionDiagnostics Complete(UpdateEntryPayload payload)
    {
        var completed = new List<string> { "entryId" };
        var unsafeReasons = new List<string>();
        if (payload.DistanceMi is null
            && payload.AvgHr is null
            && payload.MaxHr is null
            && payload.Rpe is null
            && string.IsNullOrWhiteSpace(FirstNonBlank(payload.Notes, payload.Details)))
        {
            unsafeReasons.Add("No run fields were provided.");
        }

        return new CompletionDiagnostics(
            completed,
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            unsafeReasons);
    }

    private static ValidationResult Validate(UpdateEntryPayload payload, CompletionDiagnostics completion)
    {
        var errors = new List<string>(completion.UnsafeToSaveReasons);
        if (payload.EntryId is null)
        {
            errors.Add("Resolved run id is required.");
        }

        if (payload.DistanceMi is <= 0m or > 200m)
        {
            errors.Add("Distance must be greater than 0 and no more than 200 miles.");
        }

        if (payload.AvgHr is < 30 or > 240)
        {
            errors.Add("Average heart rate must be between 30 and 240.");
        }

        if (payload.MaxHr is < 30 or > 240)
        {
            errors.Add("Maximum heart rate must be between 30 and 240.");
        }

        if (payload.Rpe is < 1 or > 10)
        {
            errors.Add("RPE must be between 1 and 10.");
        }

        return new ValidationResult(
            errors.Count == 0 ? "complete" : "invalid",
            errors.Count == 0,
            false,
            errors,
            Array.Empty<string>());
    }

    private static string BuildReasoningProposalJson(
        PlannedCommand plannedCommand,
        UpdateEntryPayload payload,
        ResolvedRunContext resolvedContext,
        IReadOnlyList<ReasoningTraceEvent> trace)
    {
        var structuredFields = new
        {
            payload.EntryType,
            payload.EntryId,
            payload.DistanceMi,
            payload.AvgHr,
            payload.MaxHr,
            payload.Rpe,
            payload.Notes,
            payload.Details
        };

        var proposal = new
        {
            capability = CapabilityIds.UpdateEntry,
            target = "last run",
            resolvedTarget = new
            {
                reference = resolvedContext.Reference,
                entryType = "run",
                entryId = resolvedContext.RunLogId,
                occurredAtUtc = resolvedContext.OccurredAtUtc
            },
            structuredFields,
            narrative = FirstNonBlank(payload.Notes, payload.Details),
            unmappedInformation = Array.Empty<string>(),
            clarificationQuestions = Array.Empty<string>(),
            confidence = plannedCommand.Confidence,
            plannerSource = "reasoning_engine",
            reasoningTrace = trace
        };

        return JsonSerializer.Serialize(proposal, JsonOptions);
    }

    private static void AddTrace(
        WorkingMemory memory,
        string goal,
        string? capabilityInvoked,
        string inputSummary,
        string outputSummary,
        string status,
        decimal? confidence,
        IReadOnlyList<string> diagnostics,
        long durationMs = 0)
    {
        memory.IterationCount++;
        memory.Trace.Add(new ReasoningTraceEvent(
            memory.IterationCount,
            goal,
            capabilityInvoked,
            inputSummary,
            outputSummary,
            status,
            confidence,
            durationMs,
            diagnostics));
    }

    private static string? FirstNonBlank(params string?[] values)
    {
        return values.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))?.Trim();
    }
}
