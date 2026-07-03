using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application.InternalTools;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class InternalToolRuntimeTests
{
    [Fact]
    public void Registry_Finds_Tool_By_Name_And_Capability()
    {
        var registry = new InternalToolRegistry(new IInternalTool[] { new EchoInternalTool() });

        var byName = registry.Find("runtime.test.echo");
        var byCapability = registry.FindByCapability("RuntimeTestEcho");

        Assert.NotNull(byName);
        Assert.NotNull(byCapability);
        Assert.Equal("runtime.test.echo", byName!.Name);
        Assert.Equal("RuntimeTestEcho", byCapability!.Capability);
        Assert.Single(registry.All);
    }

    [Fact]
    public async Task Runtime_Persists_Successful_Invocation_And_Result()
    {
        await using var db = BuildDbContext();
        var runtime = BuildRuntime(db);

        var result = await runtime.ExecuteAsync(
            new ToolInvocationRequest(
                "runtime.test.echo",
                """{"message":"hello"}""",
                "Echo hello."),
            CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("succeeded", result.Status);
        Assert.NotNull(result.InvocationId);
        Assert.NotNull(result.ResultId);

        var invocation = await db.ToolInvocations.SingleAsync();
        var persistedResult = await db.ToolResults.SingleAsync();
        Assert.Equal("runtime.test.echo", invocation.ToolName);
        Assert.Equal("1.0", invocation.ToolVersion);
        Assert.Equal("RuntimeTestEcho", invocation.Capability);
        Assert.Equal("succeeded", invocation.Status);
        Assert.NotNull(invocation.CompletedAtUtc);
        Assert.Equal(invocation.Id, persistedResult.ToolInvocationId);
        Assert.True(persistedResult.Success);
        Assert.Equal("""{"message":"hello"}""", persistedResult.OutputJson);
    }

    [Fact]
    public async Task Runtime_Persists_Failed_Invocation_And_Result()
    {
        await using var db = BuildDbContext();
        var runtime = BuildRuntime(db);

        var result = await runtime.ExecuteAsync(
            new ToolInvocationRequest(
                "runtime.test.echo",
                """{"fail":true}""",
                "Echo failure."),
            CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("failed", result.Status);
        Assert.Equal("runtime.test.echo requested failure.", result.Error);

        var invocation = await db.ToolInvocations.SingleAsync();
        var persistedResult = await db.ToolResults.SingleAsync();
        Assert.Equal("runtime.test.echo", invocation.ToolName);
        Assert.Equal("RuntimeTestEcho", invocation.Capability);
        Assert.Equal("failed", invocation.Status);
        Assert.Equal("runtime.test.echo requested failure.", invocation.Error);
        Assert.False(persistedResult.Success);
        Assert.Equal("failed", persistedResult.Status);
        Assert.Equal("runtime.test.echo requested failure.", persistedResult.Error);
    }

    [Fact]
    public async Task Runtime_Persists_Unknown_Tool_Failure()
    {
        await using var db = BuildDbContext();
        var registry = new InternalToolRegistry(Array.Empty<IInternalTool>());
        var runtime = new InternalToolRuntime(db, registry);

        var result = await runtime.ExecuteAsync(
            new ToolInvocationRequest(
                "runtime.missing",
                "{}",
                "Missing tool."),
            CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("failed", result.Status);
        Assert.Contains("Unknown internal tool", result.Error);

        var invocation = await db.ToolInvocations.SingleAsync();
        var persistedResult = await db.ToolResults.SingleAsync();
        Assert.Equal("runtime.missing", invocation.ToolName);
        Assert.Equal(string.Empty, invocation.ToolVersion);
        Assert.Equal(string.Empty, invocation.Capability);
        Assert.Equal("failed", invocation.Status);
        Assert.Contains("Unknown internal tool", invocation.Error);
        Assert.False(persistedResult.Success);
        Assert.Equal(invocation.Id, persistedResult.ToolInvocationId);
    }

    [Fact]
    public async Task Runtime_Wraps_Malformed_Input_Json_And_Persists_Safely()
    {
        await using var db = BuildDbContext();
        var runtime = BuildRuntime(db);

        var result = await runtime.ExecuteAsync(
            new ToolInvocationRequest(
                "runtime.test.echo",
                "{malformed",
                "Malformed input.",
                DiagnosticsJson: "{also malformed"),
            CancellationToken.None);

        Assert.True(result.Success);
        var invocation = await db.ToolInvocations.SingleAsync();
        var persistedResult = await db.ToolResults.SingleAsync();
        Assert.Contains("\"wasMalformed\":true", invocation.InputJson);
        Assert.Contains("\"field\":\"input\"", invocation.InputJson);
        Assert.Contains("\"raw\":\"{malformed\"", invocation.InputJson);
        Assert.Contains("\"wasMalformed\":true", invocation.DiagnosticsJson);
        Assert.Contains("\"wasMalformed\":true", persistedResult.OutputJson);
        Assert.Contains("\"field\":\"output\"", persistedResult.OutputJson);
        Assert.Contains("\"wasMalformed\":true", persistedResult.ObservationsJson);
    }

    [Fact]
    public async Task Runtime_Saves_Invocation_Before_Tool_Execution_Starts()
    {
        await using var db = BuildDbContext();
        var tool = new InspectInvocationDuringExecutionTool(db);
        var registry = new InternalToolRegistry(new IInternalTool[] { tool });
        var runtime = new InternalToolRuntime(db, registry);

        var result = await runtime.ExecuteAsync(
            new ToolInvocationRequest(
                "runtime.test.inspect_invocation",
                "{}",
                "Inspect invocation."),
            CancellationToken.None);

        Assert.True(result.Success);
        Assert.True(tool.SawRunningInvocation);
        var invocation = await db.ToolInvocations.SingleAsync();
        Assert.Equal("succeeded", invocation.Status);
    }

    [Fact]
    public async Task Runtime_Persists_Cancelled_Invocation_And_Result_With_Cancelled_Token()
    {
        await using var db = BuildDbContext();
        var registry = new InternalToolRegistry(new IInternalTool[] { new CancelledInternalTool() });
        var runtime = new InternalToolRuntime(db, registry);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var result = await runtime.ExecuteAsync(
            new ToolInvocationRequest(
                "runtime.test.cancel",
                "{}",
                "Cancel tool."),
            cts.Token);

        Assert.False(result.Success);
        Assert.Equal("cancelled", result.Status);
        var invocation = await db.ToolInvocations.SingleAsync();
        var persistedResult = await db.ToolResults.SingleAsync();
        Assert.Equal("cancelled", invocation.Status);
        Assert.Equal("cancelled", persistedResult.Status);
        Assert.False(persistedResult.Success);
    }

    private static IInternalToolRuntime BuildRuntime(CoachDbContext db)
    {
        var registry = new InternalToolRegistry(new IInternalTool[] { new EchoInternalTool() });
        return new InternalToolRuntime(db, registry);
    }

    private static CoachDbContext BuildDbContext()
    {
        var options = new DbContextOptionsBuilder<CoachDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new CoachDbContext(options);
    }

    private sealed class InspectInvocationDuringExecutionTool : IInternalTool
    {
        private readonly CoachDbContext _db;

        public InspectInvocationDuringExecutionTool(CoachDbContext db)
        {
            _db = db;
        }

        public bool SawRunningInvocation { get; private set; }

        public ToolDefinition Definition { get; } = new(
            "runtime.test.inspect_invocation",
            "RuntimeTestInspectInvocation",
            "1.0",
            "Roadmap80",
            nameof(InspectInvocationDuringExecutionTool),
            "Checks whether invocation is persisted before execution.",
            "internal_only",
            "query",
            "none",
            RequiresConfirmation: false,
            Deterministic: true,
            MayCallAI: false,
            new ToolExecutionPolicy());

        public async Task<ToolExecutionResult> ExecuteAsync(
            ToolInvocationRequest request,
            CancellationToken cancellationToken)
        {
            SawRunningInvocation = await _db.ToolInvocations.AnyAsync(
                x => x.ToolName == Definition.Name && x.Status == "running",
                cancellationToken);

            return new ToolExecutionResult(
                true,
                "succeeded",
                "{}",
                "Inspected invocation.");
        }
    }

    private sealed class CancelledInternalTool : IInternalTool
    {
        public ToolDefinition Definition { get; } = new(
            "runtime.test.cancel",
            "RuntimeTestCancel",
            "1.0",
            "Roadmap80",
            nameof(CancelledInternalTool),
            "Throws OperationCanceledException for cancellation audit tests.",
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
            throw new OperationCanceledException("cancelled for test", cancellationToken);
        }
    }
}
