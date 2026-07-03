namespace Roadmap80Coach.Domain.Entities;

public sealed class RawInput
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string SourceType { get; set; } = "chat_text";
    public string RawMessage { get; set; } = string.Empty;
    public string Origin { get; set; } = DataOrigins.RealUser;
    public DateTimeOffset ReceivedAtUtc { get; set; }
    public Guid CorrelationId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
