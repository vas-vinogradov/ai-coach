namespace Roadmap80Coach.Api.Contracts;

public sealed record RecentEntryResponse(
    Guid Id,
    string EntryType,
    DateTimeOffset OccurredAt,
    string Title,
    string Subtitle,
    string Source);
