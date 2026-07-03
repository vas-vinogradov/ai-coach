namespace Roadmap80Coach.Domain.Entities;

public sealed class RunLog
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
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
    public string Source { get; set; } = "chat";
    public string Origin { get; set; } = DataOrigins.RealUser;
    public string Status { get; set; } = "active";
    public string InferredFrom { get; set; } = string.Empty;
    public decimal? Confidence { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}
