using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Application.Entries;
using Roadmap80Coach.Api.Application.RawInputs;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("CoachDb")
    ?? "Host=localhost;Port=5432;Database=roadmap80coach;Username=coach;Password=coach";

builder.Services.AddDbContext<CoachDbContext>(options =>
    options.UseNpgsql(connectionString)
           .UseSnakeCaseNamingConvention());
builder.Services.AddScoped<IIntentClassifier, RegexIntentClassifier>();
builder.Services.AddScoped<ICommandExtractor, LogWeightCommandExtractor>();
builder.Services.AddScoped<ICommandExtractor, LogRunCommandExtractor>();
builder.Services.AddScoped<ICommandExtractor, LogMealCommandExtractor>();
builder.Services.AddScoped<IIntentRouter, IntentRouter>();
builder.Services.AddScoped<IConversationPlanner, RuleBasedConversationPlanner>();
builder.Services.AddScoped<IDomainTool, LogWeightTool>();
builder.Services.AddScoped<IDomainTool, LogRunTool>();
builder.Services.AddScoped<IDomainTool, LogMealTool>();
builder.Services.AddScoped<IDomainToolRegistry, DomainToolRegistry>();
builder.Services.AddScoped<ChatWorkflowService>();
builder.Services.AddScoped<RecentEntriesService>();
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
