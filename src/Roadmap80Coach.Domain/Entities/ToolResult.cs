namespace Roadmap80Coach.Domain.Entities;

public sealed class ToolResult
{
    public Guid Id { get; set; }
    public Guid ToolInvocationId { get; set; }
    public bool Success { get; set; }
    public string Status { get; set; } = string.Empty;
    public string OutputJson { get; set; } = "{}";
    public string OutputSummary { get; set; } = string.Empty;
    public string? ObservationsJson { get; set; }
    public string? CreatedObjectType { get; set; }
    public Guid? CreatedObjectId { get; set; }
    public string? UpdatedObjectType { get; set; }
    public Guid? UpdatedObjectId { get; set; }
    public string? ValidationErrorsJson { get; set; }
    public string? WarningsJson { get; set; }
    public string? DiagnosticsJson { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
