namespace Roadmap80Coach.Api.Application.InternalTools;

public sealed record ToolDefinition(
    string Name,
    string Capability,
    string Version,
    string Provider,
    string Implementation,
    string Description,
    string Visibility,
    string Category,
    string SideEffectLevel,
    bool RequiresConfirmation,
    bool Deterministic,
    bool MayCallAI,
    ToolExecutionPolicy ExecutionPolicy);

public sealed record ToolExecutionPolicy(
    bool SupportsRetry = false,
    int RetryCount = 0,
    int MaxDurationMs = 30000,
    bool RequiresNetwork = false,
    bool RequiresAI = false,
    bool FallbackAllowed = false,
    bool Cancellable = false,
    bool Parallelizable = false);

public sealed record ToolInvocationRequest(
    string ToolName,
    string InputJson,
    string InputSummary,
    string Actor = "csharp_orchestrator",
    Guid? ReasoningSessionId = null,
    Guid? DraftProposalId = null,
    Guid? CommandProposalId = null,
    Guid? RawInputId = null,
    string? DiagnosticsJson = null);

public sealed record ToolExecutionResult(
    bool Success,
    string Status,
    string OutputJson,
    string OutputSummary,
    string? ObservationsJson = null,
    string? CreatedObjectType = null,
    Guid? CreatedObjectId = null,
    string? UpdatedObjectType = null,
    Guid? UpdatedObjectId = null,
    string? ValidationErrorsJson = null,
    string? WarningsJson = null,
    string? DiagnosticsJson = null,
    string? Error = null,
    Guid? InvocationId = null,
    Guid? ResultId = null);

public interface IInternalTool
{
    ToolDefinition Definition { get; }
    Task<ToolExecutionResult> ExecuteAsync(ToolInvocationRequest request, CancellationToken cancellationToken);
}

public interface IInternalToolRegistry
{
    IReadOnlyCollection<ToolDefinition> All { get; }
    ToolDefinition? Find(string name);
    ToolDefinition? FindByCapability(string capability);
    IInternalTool? FindTool(string name);
}

public interface IInternalToolRuntime
{
    Task<ToolExecutionResult> ExecuteAsync(ToolInvocationRequest request, CancellationToken cancellationToken);
}
