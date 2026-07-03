namespace Roadmap80Coach.Api.Application.Conversation;

public sealed class AiPlanningOptions
{
    public bool Enabled { get; set; }
    public string Model { get; set; } = "gpt-4.1-mini";
    public string ApiKeyEnvironmentVariable { get; set; } = "OPENAI_API_KEY";
    public decimal MinimumConfidenceThreshold { get; set; } = 0.75m;
    public decimal RuleBasedMinimumConfidence { get; set; } = 0.75m;
}
