namespace Roadmap80Coach.Domain.Entities;

public sealed class FrictionLog
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Area { get; set; }
    public string Severity { get; set; } = "medium";
    public string Status { get; set; } = "open";
    public DateTimeOffset CreatedAtUtc { get; set; }
}
