namespace Roadmap80Coach.Domain.Commands;

public sealed class UpdateLastEntryPayload
{
    public string EntryType { get; set; } = string.Empty;
    public string? Details { get; set; }
    public decimal? Amount { get; set; }
    public string? Unit { get; set; }
}
