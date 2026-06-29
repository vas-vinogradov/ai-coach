namespace Roadmap80Coach.Domain.Entities;

public sealed class RawInputAttachment
{
    public Guid Id { get; set; }
    public Guid RawInputId { get; set; }
    public Guid UserId { get; set; }
    public string AttachmentType { get; set; } = "image";
    public string ContentType { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string StorageUri { get; set; } = string.Empty;
    public string StorageProvider { get; set; } = "local_dev";
    public long SizeBytes { get; set; }
    public string Sha256Hash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}
