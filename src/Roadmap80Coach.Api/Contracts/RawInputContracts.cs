namespace Roadmap80Coach.Api.Contracts;

public sealed record RawInputAttachmentResponse(
    Guid AttachmentId,
    string AttachmentType,
    string ContentType,
    string OriginalFileName,
    string StorageUri,
    string StorageProvider,
    long SizeBytes,
    string Sha256Hash);

public sealed record ImageRunEvidenceResponse(
    Guid RawInputId,
    Guid UserId,
    string SourceType,
    string RawMessage,
    Guid CorrelationId,
    IReadOnlyList<RawInputAttachmentResponse> Attachments);

public sealed record ManualRunProposalRequest(
    Guid UserId,
    int DistanceM,
    int DurationS,
    decimal EnteredDistance,
    string EnteredDistanceUnit,
    string EnteredDuration,
    DateTimeOffset? StartedAtUtc,
    int? AvgHr,
    int? MaxHr,
    int? Rpe,
    string? Notes);
