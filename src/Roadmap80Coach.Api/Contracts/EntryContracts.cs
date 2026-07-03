namespace Roadmap80Coach.Api.Contracts;

public sealed record RecentEntryResponse(
    Guid Id,
    string EntryType,
    DateTimeOffset OccurredAt,
    string Title,
    string Subtitle,
    string Source,
    string Origin,
    decimal? WeightKg = null,
    decimal? DistanceMi = null,
    int? CaloriesKcal = null,
    string? Details = null,
    decimal? Amount = null,
    string? Unit = null);

public sealed record UpdateEntryRequest(
    decimal? WeightKg,
    decimal? DistanceMi,
    int? CaloriesKcal,
    string? Details,
    decimal? Amount,
    string? Unit,
    string? Notes = null,
    int? AvgHr = null,
    int? MaxHr = null,
    int? Rpe = null);
