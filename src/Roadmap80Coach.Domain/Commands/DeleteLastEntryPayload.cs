namespace Roadmap80Coach.Domain.Commands;

public sealed class DeleteLastEntryPayload
{
    public string EntryType { get; set; } = string.Empty;
    public DateTimeOffset? DayUtc { get; set; }
}
