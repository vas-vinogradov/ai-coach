namespace Roadmap80Coach.Domain.Commands;

public sealed class DeleteEntryPayload
{
    public string EntryType { get; set; } = string.Empty;
    public Guid? EntryId { get; set; }
}
