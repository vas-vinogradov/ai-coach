namespace Roadmap80Coach.Domain.Commands;

public sealed class LogCapturePayload
{
    public string EntryType { get; set; } = string.Empty;
    public DateTimeOffset OccurredAtUtc { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public decimal? Amount { get; set; }
    public string? Unit { get; set; }
    public string Source { get; set; } = "chat";
    public string InferredFrom { get; set; } = "rule_based_text";
    public decimal? Confidence { get; set; }
}
