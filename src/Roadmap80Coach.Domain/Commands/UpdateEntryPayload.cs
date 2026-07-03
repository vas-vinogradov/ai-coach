namespace Roadmap80Coach.Domain.Commands;

public sealed class UpdateEntryPayload
{
    public string EntryType { get; set; } = string.Empty;
    public Guid? EntryId { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? DistanceMi { get; set; }
    public int? CaloriesKcal { get; set; }
    public string? Details { get; set; }
    public decimal? Amount { get; set; }
    public string? Unit { get; set; }
    public string? Notes { get; set; }
    public int? AvgHr { get; set; }
    public int? MaxHr { get; set; }
    public int? Rpe { get; set; }
}
