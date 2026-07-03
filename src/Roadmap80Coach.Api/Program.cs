using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Cleanup;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Application.Entries;
using Roadmap80Coach.Api.Application.Friction;
using Roadmap80Coach.Api.Application.InternalTools;
using Roadmap80Coach.Api.Application.RawInputs;
using Roadmap80Coach.Api.Application.Reasoning;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.Configure<AiPlanningOptions>(builder.Configuration.GetSection("Roadmap80:AI"));

var connectionString = builder.Configuration.GetConnectionString("CoachDb")
    ?? "Host=localhost;Port=5432;Database=roadmap80_dev;Username=coach;Password=coach";
var roadmapEnvironment = builder.Configuration["Roadmap80:Environment"]
    ?? builder.Environment.EnvironmentName;
var databaseName = new Npgsql.NpgsqlConnectionStringBuilder(connectionString).Database
    ?? "unknown";

builder.Services.AddDbContext<CoachDbContext>(options =>
    options.UseNpgsql(connectionString)
           .UseSnakeCaseNamingConvention());
builder.Services.AddSingleton<ICapabilityRegistry, CapabilityRegistry>();
builder.Services.AddSingleton<ICanonicalProposalMapper, CanonicalProposalMapper>();
builder.Services.AddHttpClient<IAiConversationPlanner, OpenAiConversationPlanner>();
builder.Services.AddScoped<IConversationPlanner, CompositeConversationPlanner>();
builder.Services.AddScoped<IDomainTool, LogWeightTool>();
builder.Services.AddScoped<IDomainTool, LogRunTool>();
builder.Services.AddScoped<IDomainTool, LogMealTool>();
builder.Services.AddScoped<IDomainTool, LogCaptureTool>();
builder.Services.AddScoped<IDomainTool, LogFrictionTool>();
builder.Services.AddScoped<IDomainTool, DeleteLastEntryTool>();
builder.Services.AddScoped<IDomainTool, UpdateLastEntryTool>();
builder.Services.AddScoped<IDomainTool, DeleteEntryTool>();
builder.Services.AddScoped<IDomainTool, UpdateEntryTool>();
builder.Services.AddScoped<IDomainToolRegistry, DomainToolRegistry>();
builder.Services.AddScoped<IInternalTool, EchoInternalTool>();
builder.Services.AddScoped<IInternalToolRegistry, InternalToolRegistry>();
builder.Services.AddScoped<IInternalToolRuntime, InternalToolRuntime>();
builder.Services.AddScoped<ILastRunContextResolver, LastRunContextResolver>();
builder.Services.AddScoped<IRunUpdateReasoningEngine, RunUpdateReasoningEngine>();
builder.Services.AddScoped<IReasoningObservability, ReasoningObservabilityService>();
builder.Services.AddScoped<ReasoningQueryService>();
builder.Services.AddScoped<ChatWorkflowService>();
builder.Services.AddScoped<RecentEntriesService>();
builder.Services.AddScoped<EntryMutationService>();
builder.Services.AddScoped<FrictionLogService>();
builder.Services.AddScoped<DataCleanupService>();
builder.Services.Configure<AttachmentStorageOptions>(
    builder.Configuration.GetSection("AttachmentStorage"));
builder.Services.AddSingleton<IAttachmentStorage, LocalAttachmentStorage>();
builder.Services.AddScoped<ImageRunEvidenceService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapPost("/api/chat/messages", async (
    ChatMessageRequest request,
    ChatWorkflowService workflow,
    CancellationToken cancellationToken) =>
{
    var response = await workflow.ProcessChatMessageAsync(request, cancellationToken);
    return Results.Ok(response);
});

app.MapGet("/api/chat/messages", async (
    int? limit,
    ChatWorkflowService workflow,
    CancellationToken cancellationToken) =>
{
    var messages = await workflow.GetRecentMessagesAsync(limit ?? 100, cancellationToken);
    return Results.Ok(messages);
});

app.MapPost("/api/command-proposals/{proposalId:guid}/confirm", async (
    Guid proposalId,
    ConfirmProposalRequest request,
    ChatWorkflowService workflow,
    CancellationToken cancellationToken) =>
{
    var result = await workflow.ConfirmProposalAsync(proposalId, request.UserId, cancellationToken);
    if (!result.Success)
    {
        return Results.BadRequest(new { message = result.Message });
    }

    return Results.Ok(new { message = result.Message });
});

app.MapPost("/api/command-proposals/{proposalId:guid}/reject", async (
    Guid proposalId,
    ConfirmProposalRequest request,
    ChatWorkflowService workflow,
    CancellationToken cancellationToken) =>
{
    var result = await workflow.RejectProposalAsync(proposalId, request.UserId, cancellationToken);
    if (!result.Success)
    {
        return Results.BadRequest(new { message = result.Message });
    }

    return Results.Ok(new { message = result.Message });
});

app.MapGet("/api/command-proposals/pending", async (
    int? limit,
    ChatWorkflowService workflow,
    CancellationToken cancellationToken) =>
{
    var proposals = await workflow.GetPendingProposalsAsync(limit ?? 20, cancellationToken);
    return Results.Ok(proposals);
});

app.MapGet("/api/entries/recent", async (
    int? limit,
    RecentEntriesService service,
    CancellationToken cancellationToken) =>
{
    var entries = await service.GetRecentAsync(limit ?? 50, cancellationToken);
    return Results.Ok(entries);
});

app.MapGet("/api/environment", () =>
{
    return Results.Ok(new EnvironmentInfoResponse(
        roadmapEnvironment,
        databaseName));
});

app.MapGet("/api/friction/open", async (
    int? limit,
    FrictionLogService service,
    CancellationToken cancellationToken) =>
{
    var logs = await service.GetOpenAsync(limit ?? 50, cancellationToken);
    return Results.Ok(logs);
});

app.MapGet("/api/reasoning/sessions", async (
    int? limit,
    ReasoningQueryService service,
    CancellationToken cancellationToken) =>
{
    var sessions = await service.GetRecentSessionsAsync(limit ?? 20, cancellationToken);
    return Results.Ok(sessions);
});

app.MapGet("/api/reasoning/sessions/{id:guid}", async (
    Guid id,
    ReasoningQueryService service,
    CancellationToken cancellationToken) =>
{
    var session = await service.GetSessionAsync(id, cancellationToken);
    return session is null ? Results.NotFound() : Results.Ok(session);
});

app.MapPatch("/api/entries/{entryType}/{id:guid}", async (
    string entryType,
    Guid id,
    UpdateEntryRequest request,
    EntryMutationService service,
    CancellationToken cancellationToken) =>
{
    var result = await service.UpdateAsync(entryType, id, request, cancellationToken);
    return result.Success
        ? Results.Ok(new { message = result.Message })
        : Results.BadRequest(new { message = result.Message });
});

app.MapDelete("/api/entries/{entryType}/{id:guid}", async (
    string entryType,
    Guid id,
    EntryMutationService service,
    CancellationToken cancellationToken) =>
{
    var result = await service.DeleteAsync(entryType, id, cancellationToken);
    return result.Success
        ? Results.Ok(new { message = result.Message })
        : Results.BadRequest(new { message = result.Message });
});

if (string.Equals(roadmapEnvironment, "Development", StringComparison.OrdinalIgnoreCase))
{
    app.MapPost("/api/dev/cleanup/non-real-data", async (
        CleanupNonRealDataRequest request,
        DataCleanupService service,
        CancellationToken cancellationToken) =>
    {
        var result = await service.DeleteNonRealDataAsync(request.ConfirmText, cancellationToken);
        return result.Success
            ? Results.Ok(result.Response)
            : Results.BadRequest(new { message = result.Error });
    });
}

app.MapPost("/api/raw-inputs/image-run-evidence", async (
    HttpRequest request,
    ImageRunEvidenceService service,
    CancellationToken cancellationToken) =>
{
    if (!request.HasFormContentType)
    {
        return Results.BadRequest(new { message = "Expected multipart form data." });
    }

    var form = await request.ReadFormAsync(cancellationToken);
    if (!Guid.TryParse(form["userId"], out var userId))
    {
        return Results.BadRequest(new { message = "A valid userId is required." });
    }

    var streams = new List<Stream>();
    try
    {
        var uploads = new List<RawInputAttachmentUpload>();
        foreach (var file in form.Files)
        {
            if (file.Length <= 0)
            {
                return Results.BadRequest(new { message = "Image attachments must not be empty." });
            }

            var stream = file.OpenReadStream();
            streams.Add(stream);
            uploads.Add(new RawInputAttachmentUpload(
                file.FileName,
                file.ContentType,
                stream));
        }

        var result = await service.CreateImageEvidenceAsync(
            userId,
            form["message"].FirstOrDefault(),
            form["origin"].FirstOrDefault(),
            uploads,
            cancellationToken);

        return result.Success
            ? Results.Ok(result.Response)
            : Results.BadRequest(new { message = result.Error });
    }
    finally
    {
        foreach (var stream in streams)
        {
            await stream.DisposeAsync();
        }
    }
});

app.MapPost("/api/raw-inputs/{rawInputId:guid}/run-proposals/manual-stub", async (
    Guid rawInputId,
    ManualRunProposalRequest request,
    ImageRunEvidenceService service,
    CancellationToken cancellationToken) =>
{
    var result = await service.CreateManualRunProposalAsync(rawInputId, request, cancellationToken);
    return result.Success
        ? Results.Ok(result.Response)
        : Results.BadRequest(new { message = result.Error });
});

app.Run();

public partial class Program;
