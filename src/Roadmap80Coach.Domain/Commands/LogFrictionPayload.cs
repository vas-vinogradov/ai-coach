namespace Roadmap80Coach.Domain.Commands;

public sealed class LogFrictionPayload
{
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Area { get; set; }
    public string? Severity { get; set; }
}
