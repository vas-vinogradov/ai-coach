using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Application.InternalTools;

public sealed class InternalToolRuntime : IInternalToolRuntime
{
    private readonly CoachDbContext _db;
    private readonly IInternalToolRegistry _registry;

    public InternalToolRuntime(CoachDbContext db, IInternalToolRegistry registry)
    {
        _db = db;
        _registry = registry;
    }

    public async Task<ToolExecutionResult> ExecuteAsync(
        ToolInvocationRequest request,
        CancellationToken cancellationToken)
    {
        var auditPersistenceToken = cancellationToken.IsCancellationRequested
            ? CancellationToken.None
            : cancellationToken;
        var now = DateTimeOffset.UtcNow;
        var tool = _registry.FindTool(request.ToolName);
        var definition = tool?.Definition;
        var invocation = new ToolInvocation
        {
            Id = Guid.NewGuid(),
            ReasoningSessionId = request.ReasoningSessionId,
            DraftProposalId = request.DraftProposalId,
            CommandProposalId = request.CommandProposalId,
            RawInputId = request.RawInputId,
            ToolName = request.ToolName,
            ToolVersion = definition?.Version ?? string.Empty,
            Capability = definition?.Capability ?? string.Empty,
            Sequence = await NextSequenceAsync(request.ReasoningSessionId, cancellationToken),
            Actor = Normalize(request.Actor, "csharp_orchestrator"),
            InputJson = NormalizeJson(request.InputJson, "input"),
            InputSummary = Normalize(request.InputSummary, string.Empty),
            StartedAtUtc = now,
            Status = "running",
            DiagnosticsJson = NormalizeOptionalJson(request.DiagnosticsJson, "diagnostics")
        };

        _db.ToolInvocations.Add(invocation);
        await _db.SaveChangesAsync(auditPersistenceToken);

        if (tool is null)
        {
            var unknownResult = new ToolExecutionResult(
                false,
                "failed",
                "{}",
                "Tool was not registered.",
                Error: $"Unknown internal tool '{request.ToolName}'.");
            await PersistResultAsync(invocation, unknownResult, DateTimeOffset.UtcNow, CancellationToken.None);
            return unknownResult with
            {
                InvocationId = invocation.Id,
                ResultId = await FindResultIdAsync(invocation.Id, CancellationToken.None)
            };
        }

        var stopwatch = Stopwatch.StartNew();
        ToolExecutionResult result;
        try
        {
            result = await tool.ExecuteAsync(request, cancellationToken);
        }
        catch (OperationCanceledException ex)
        {
            result = new ToolExecutionResult(
                false,
                "cancelled",
                "{}",
                "Tool execution was cancelled.",
                Error: ex.Message);
        }
        catch (Exception ex)
        {
            result = new ToolExecutionResult(
                false,
                "failed",
                "{}",
                "Tool execution failed.",
                Error: ex.Message);
        }

        stopwatch.Stop();
        var persistenceToken = result.Status.Equals("cancelled", StringComparison.OrdinalIgnoreCase)
            ? CancellationToken.None
            : cancellationToken;
        await PersistResultAsync(invocation, result, DateTimeOffset.UtcNow, persistenceToken, stopwatch.ElapsedMilliseconds);
        var resultId = await FindResultIdAsync(invocation.Id, persistenceToken);
        return result with
        {
            InvocationId = invocation.Id,
            ResultId = resultId
        };
    }

    private async Task<int> NextSequenceAsync(Guid? reasoningSessionId, CancellationToken cancellationToken)
    {
        if (reasoningSessionId is null)
        {
            return 1;
        }

        var current = await _db.ToolInvocations
            .Where(x => x.ReasoningSessionId == reasoningSessionId)
            .MaxAsync(x => (int?)x.Sequence, cancellationToken);

        return (current ?? 0) + 1;
    }

    private async Task PersistResultAsync(
        ToolInvocation invocation,
        ToolExecutionResult result,
        DateTimeOffset completedAtUtc,
        CancellationToken cancellationToken,
        long? durationMs = null)
    {
        invocation.CompletedAtUtc = completedAtUtc;
        invocation.Status = result.Status;
        invocation.DurationMs = durationMs ?? (long)(completedAtUtc - invocation.StartedAtUtc).TotalMilliseconds;
        invocation.DiagnosticsJson = NormalizeOptionalJson(result.DiagnosticsJson, "diagnostics") ?? invocation.DiagnosticsJson;
        invocation.Error = result.Error;

        var toolResult = new ToolResult
        {
            Id = Guid.NewGuid(),
            ToolInvocationId = invocation.Id,
            Success = result.Success,
            Status = result.Status,
            OutputJson = NormalizeJson(result.OutputJson, "output"),
            OutputSummary = Normalize(result.OutputSummary, string.Empty),
            ObservationsJson = NormalizeOptionalJson(result.ObservationsJson, "observations"),
            CreatedObjectType = result.CreatedObjectType,
            CreatedObjectId = result.CreatedObjectId,
            UpdatedObjectType = result.UpdatedObjectType,
            UpdatedObjectId = result.UpdatedObjectId,
            ValidationErrorsJson = NormalizeOptionalJson(result.ValidationErrorsJson, "validationErrors"),
            WarningsJson = NormalizeOptionalJson(result.WarningsJson, "warnings"),
            DiagnosticsJson = NormalizeOptionalJson(result.DiagnosticsJson, "diagnostics"),
            Error = result.Error,
            CreatedAtUtc = completedAtUtc
        };
        _db.ToolResults.Add(toolResult);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Guid?> FindResultIdAsync(Guid invocationId, CancellationToken cancellationToken)
    {
        return await _db.ToolResults
            .Where(x => x.ToolInvocationId == invocationId)
            .Select(x => (Guid?)x.Id)
            .SingleOrDefaultAsync(cancellationToken);
    }

    private static string Normalize(string? value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

    private static string NormalizeJson(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "{}";
        }

        try
        {
            using var _ = JsonDocument.Parse(value);
            return value;
        }
        catch (JsonException)
        {
            return JsonSerializer.Serialize(new
            {
                wasMalformed = true,
                field = fieldName,
                raw = value
            });
        }
    }

    private static string? NormalizeOptionalJson(string? value, string fieldName)
    {
        return string.IsNullOrWhiteSpace(value) ? null : NormalizeJson(value, fieldName);
    }
}
