namespace Roadmap80Coach.Api.Contracts;

public sealed record FrictionLogResponse(
    Guid Id,
    string Type,
    string Title,
    string Description,
    string? Area,
    string Severity,
    string Status,
    DateTimeOffset CreatedAtUtc);
