namespace Roadmap80Coach.Domain.Entities;

public sealed class WeightLog
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset MeasuredAtUtc { get; set; }
    public decimal WeightKg { get; set; }
    public decimal EnteredValue { get; set; }
    public string EnteredUnit { get; set; } = string.Empty;
    public string Source { get; set; } = "chat";
    public string Origin { get; set; } = DataOrigins.RealUser;
    public string Status { get; set; } = "active";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}
