using System.Text.Json;

namespace Roadmap80Coach.Api.Application.InternalTools;

public sealed class EchoInternalTool : IInternalTool
{
    public ToolDefinition Definition { get; } = new(
        "runtime.test.echo",
        "RuntimeTestEcho",
        "1.0",
        "Roadmap80",
        nameof(EchoInternalTool),
        "Echoes structured input for internal tool runtime tests.",
        "internal_only",
        "query",
        "none",
        RequiresConfirmation: false,
        Deterministic: true,
        MayCallAI: false,
        new ToolExecutionPolicy());

    public Task<ToolExecutionResult> ExecuteAsync(
        ToolInvocationRequest request,
        CancellationToken cancellationToken)
    {
        if (ShouldFail(request.InputJson))
        {
            return Task.FromResult(new ToolExecutionResult(
                false,
                "failed",
                "{}",
                "Echo tool failed as requested.",
                Error: "runtime.test.echo requested failure."));
        }

        return Task.FromResult(new ToolExecutionResult(
            true,
            "succeeded",
            request.InputJson,
            "Echoed input.",
            ObservationsJson: request.InputJson));
    }

    private static bool ShouldFail(string inputJson)
    {
        try
        {
            using var document = JsonDocument.Parse(inputJson);
            return document.RootElement.TryGetProperty("fail", out var fail)
                && fail.ValueKind == JsonValueKind.True;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
