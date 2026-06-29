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
    public DateTimeOffset CreatedAtUtc { get; set; }
}
