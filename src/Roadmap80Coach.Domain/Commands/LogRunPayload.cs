namespace Roadmap80Coach.Domain.Commands;

public sealed class LogRunPayload
{
    public int DistanceM { get; set; }
    public int DurationS { get; set; }
    public decimal EnteredDistance { get; set; }
    public string EnteredDistanceUnit { get; set; } = string.Empty;
    public string EnteredDuration { get; set; } = string.Empty;
    public DateTimeOffset? StartedAtUtc { get; set; }
    public int? AvgHr { get; set; }
    public int? MaxHr { get; set; }
    public int? Rpe { get; set; }
    public string? Notes { get; set; }
    public string Source { get; set; } = string.Empty;
    public string InferredFrom { get; set; } = string.Empty;
    public decimal? Confidence { get; set; }
}
