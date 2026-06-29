namespace Roadmap80Coach.Domain.Commands;

public sealed class LogWeightPayload
{
    public DateTimeOffset MeasuredAtUtc { get; set; }
    public decimal EnteredValue { get; set; }
    public string EnteredUnit { get; set; } = string.Empty;
    public decimal WeightKg { get; set; }
}
