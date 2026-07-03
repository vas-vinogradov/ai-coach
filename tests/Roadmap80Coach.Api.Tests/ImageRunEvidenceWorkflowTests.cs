using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Roadmap80Coach.Api.Application;
using Roadmap80Coach.Api.Application.Conversation;
using Roadmap80Coach.Api.Application.RawInputs;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Api.Tools;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class ImageRunEvidenceWorkflowTests
{
    [Fact]
    public async Task Upload_Creates_RawInput_Attachment_Metadata_And_Stored_File_Only()
    {
        await using var db = BuildDbContext();
        var storageRoot = BuildStorageRoot();
        var service = BuildImageEvidenceService(db, storageRoot);
        var userId = Guid.NewGuid();
        var bytes = new byte[] { 1, 2, 3, 4, 5 };

        var result = await service.CreateImageEvidenceAsync(
            userId,
            "watch screenshot",
            "codex_test",
            new[]
            {
                new RawInputAttachmentUpload(
                    "run.png",
                    "image/png",
                    new MemoryStream(bytes))
            },
            CancellationToken.None);

        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.Response);
        Assert.Equal(1, await db.RawInputs.CountAsync());
        Assert.Equal(1, await db.RawInputAttachments.CountAsync());
        Assert.Equal(0, await db.CommandProposals.CountAsync());
        Assert.Equal(0, await db.RunLogs.CountAsync());

        var rawInput = await db.RawInputs.SingleAsync();
        Assert.Equal(userId, rawInput.UserId);
        Assert.Equal("image_evidence", rawInput.SourceType);
        Assert.Equal("watch screenshot", rawInput.RawMessage);

        var attachment = await db.RawInputAttachments.SingleAsync();
        Assert.Equal(rawInput.Id, attachment.RawInputId);
        Assert.Equal(userId, attachment.UserId);
        Assert.Equal("image", attachment.AttachmentType);
        Assert.Equal("image/png", attachment.ContentType);
        Assert.Equal("run.png", attachment.OriginalFileName);
        Assert.Equal("local_dev", attachment.StorageProvider);
        Assert.Equal(bytes.Length, attachment.SizeBytes);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), attachment.Sha256Hash);
        Assert.StartsWith($"local://raw-input-attachments/{rawInput.Id}/", attachment.StorageUri);

        var storedFiles = Directory.GetFiles(Path.Combine(storageRoot, rawInput.Id.ToString()));
        var storedFile = Assert.Single(storedFiles);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(storedFile));
    }

    [Fact]
    public async Task ManualStub_Creates_Linked_Proposal_And_Confirm_Commits_ImageEvidence_RunLog()
    {
        await using var db = BuildDbContext();
        var storageRoot = BuildStorageRoot();
        var service = BuildImageEvidenceService(db, storageRoot);
        var workflow = BuildWorkflow(db);
        var userId = Guid.NewGuid();

        var upload = await service.CreateImageEvidenceAsync(
            userId,
            "watch screenshot",
            "codex_test",
            new[]
            {
                new RawInputAttachmentUpload(
                    "run.webp",
                    "image/webp",
                    new MemoryStream(new byte[] { 9, 8, 7, 6 }))
            },
            CancellationToken.None);

        Assert.True(upload.Success, upload.Error);
        var rawInputId = upload.Response!.RawInputId;

        var proposalResult = await service.CreateManualRunProposalAsync(
            rawInputId,
            new ManualRunProposalRequest(
                userId,
                8047,
                3300,
                5m,
                "mi",
                "manual from screenshot",
                null,
                null,
                null,
                4,
                "manual stub"),
            CancellationToken.None);

        Assert.True(proposalResult.Success, proposalResult.Error);
        Assert.NotNull(proposalResult.Response);
        Assert.Equal("log_run", proposalResult.Response!.ToolName);
        Assert.Null(proposalResult.Response.Confidence);
        Assert.Equal(1, await db.CommandProposals.CountAsync());
        Assert.Equal(0, await db.RunLogs.CountAsync());

        var proposal = await db.CommandProposals.SingleAsync();
        Assert.Equal(rawInputId, proposal.RawInputId);
        Assert.Null(proposal.Confidence);

        var confirm = await workflow.ConfirmProposalAsync(proposal.Id, userId, CancellationToken.None);

        Assert.True(confirm.Success);
        var run = await db.RunLogs.SingleAsync();
        Assert.Equal(8047, run.DistanceM);
        Assert.Equal(3300, run.DurationS);
        Assert.Equal("image_evidence", run.Source);
        Assert.Equal("manual_stub", run.InferredFrom);
        Assert.Null(run.Confidence);
    }

    [Fact]
    public async Task Upload_Rejects_Unsupported_Content_Type()
    {
        await using var db = BuildDbContext();
        var service = BuildImageEvidenceService(db, BuildStorageRoot());

        var result = await service.CreateImageEvidenceAsync(
            Guid.NewGuid(),
            null,
            "codex_test",
            new[]
            {
                new RawInputAttachmentUpload(
                    "run.gif",
                    "image/gif",
                    new MemoryStream(new byte[] { 1 }))
            },
            CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("Only JPEG, PNG, and WebP image attachments are supported.", result.Error);
        Assert.Equal(0, await db.RawInputs.CountAsync());
        Assert.Equal(0, await db.RawInputAttachments.CountAsync());
    }

    private static ImageRunEvidenceService BuildImageEvidenceService(CoachDbContext db, string storageRoot)
    {
        var storage = new LocalAttachmentStorage(
            Options.Create(new AttachmentStorageOptions { RootPath = storageRoot }),
            new TestHostEnvironment());

        return new ImageRunEvidenceService(db, storage);
    }

    private static ChatWorkflowService BuildWorkflow(CoachDbContext db)
    {
        var intentClassifier = new RegexIntentClassifier();
        var commandExtractors = new ICommandExtractor[]
        {
            new LogWeightCommandExtractor(),
            new LogRunCommandExtractor()
        };
        var intentRouter = new IntentRouter(commandExtractors);
        var planner = new RuleBasedConversationPlanner(intentClassifier, intentRouter);
        var tools = new IDomainTool[]
        {
            new LogWeightTool(),
            new LogRunTool()
        };
        var registry = new DomainToolRegistry(tools);
        return new ChatWorkflowService(planner, registry, db);
    }

    private static CoachDbContext BuildDbContext()
    {
        var options = new DbContextOptionsBuilder<CoachDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new CoachDbContext(options);
    }

    private static string BuildStorageRoot()
    {
        return Path.Combine(Path.GetTempPath(), "roadmap80coach-tests", Guid.NewGuid().ToString());
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Roadmap80Coach.Api.Tests";
        public string ContentRootPath { get; set; } = Directory.GetCurrentDirectory();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
