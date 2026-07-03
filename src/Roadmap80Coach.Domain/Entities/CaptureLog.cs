namespace Roadmap80Coach.Domain.Entities;

public sealed class CaptureLog
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string EntryType { get; set; } = string.Empty;
    public DateTimeOffset OccurredAtUtc { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public decimal? Amount { get; set; }
    public string? Unit { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Origin { get; set; } = DataOrigins.RealUser;
    public string Status { get; set; } = "active";
    public string InferredFrom { get; set; } = string.Empty;
    public decimal? Confidence { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}
