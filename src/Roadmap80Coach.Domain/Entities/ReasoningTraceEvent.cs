namespace Roadmap80Coach.Domain.Entities;

public sealed class ReasoningTraceEvent
{
    public Guid Id { get; set; }
    public Guid ReasoningSessionId { get; set; }
    public int Sequence { get; set; }
    public DateTimeOffset TimestampUtc { get; set; }
    public string Stage { get; set; } = string.Empty;
    public string Capability { get; set; } = string.Empty;
    public long? DurationMs { get; set; }
    public string InputSummary { get; set; } = string.Empty;
    public string OutputSummary { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? DiagnosticsJson { get; set; }
    public string? AiModel { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    public int? TotalTokens { get; set; }
    public long? LatencyMs { get; set; }
    public decimal? Confidence { get; set; }
    public string? Error { get; set; }
}
