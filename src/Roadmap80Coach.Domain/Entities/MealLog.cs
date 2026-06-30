namespace Roadmap80Coach.Domain.Entities;

public sealed class MealLog
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset MealAtUtc { get; set; }
    public string MealType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int? CaloriesKcal { get; set; }
    public decimal? ProteinG { get; set; }
    public decimal? CarbsG { get; set; }
    public decimal? FatG { get; set; }
    public string Source { get; set; } = string.Empty;
    public string InferredFrom { get; set; } = string.Empty;
    public decimal? Confidence { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
