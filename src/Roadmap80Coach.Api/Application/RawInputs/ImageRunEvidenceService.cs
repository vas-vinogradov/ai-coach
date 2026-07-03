using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Domain.Tools;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Application.RawInputs;

public sealed class AttachmentStorageOptions
{
    public string? RootPath { get; set; }
}

public sealed record RawInputAttachmentUpload(
    string OriginalFileName,
    string ContentType,
    Stream Content);

public sealed record StoredAttachment(
    string StorageUri,
    string StorageProvider,
    long SizeBytes,
    string Sha256Hash);

public interface IAttachmentStorage
{
    Task<StoredAttachment> StoreAsync(
        Guid rawInputId,
        Guid attachmentId,
        string originalFileName,
        Stream content,
        CancellationToken cancellationToken);
}

public sealed class LocalAttachmentStorage : IAttachmentStorage
{
    private readonly string _rootPath;

    public LocalAttachmentStorage(
        IOptions<AttachmentStorageOptions> options,
        IHostEnvironment environment)
    {
        _rootPath = options.Value.RootPath ?? FindRepoStorageRoot(environment.ContentRootPath);
    }

    public async Task<StoredAttachment> StoreAsync(
        Guid rawInputId,
        Guid attachmentId,
        string originalFileName,
        Stream content,
        CancellationToken cancellationToken)
    {
        var safeFileName = GetSafeFileName(originalFileName);
        var storedFileName = $"{attachmentId}-{safeFileName}";
        var directory = Path.Combine(_rootPath, rawInputId.ToString());
        Directory.CreateDirectory(directory);

        var path = Path.Combine(directory, storedFileName);
        await using var file = File.Create(path);
        using var sha256 = SHA256.Create();
        var buffer = new byte[81920];
        long totalBytes = 0;

        while (true)
        {
            var read = await content.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                break;
            }

            await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            sha256.TransformBlock(buffer, 0, read, null, 0);
            totalBytes += read;
        }

        sha256.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        var hash = Convert.ToHexString(sha256.Hash!).ToLowerInvariant();
        var storageUri = $"local://raw-input-attachments/{rawInputId}/{storedFileName}";

        return new StoredAttachment(storageUri, "local_dev", totalBytes, hash);
    }

    private static string FindRepoStorageRoot(string startPath)
    {
        var directory = new DirectoryInfo(startPath);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Roadmap80Coach.sln")))
            {
                return Path.Combine(directory.FullName, "storage", "raw-input-attachments");
            }

            directory = directory.Parent;
        }

        return Path.Combine(startPath, "storage", "raw-input-attachments");
    }

    private static string GetSafeFileName(string originalFileName)
    {
        var fileName = Path.GetFileName(originalFileName);
        foreach (var invalidChar in Path.GetInvalidFileNameChars())
        {
            fileName = fileName.Replace(invalidChar, '-');
        }

        return string.IsNullOrWhiteSpace(fileName) ? "attachment" : fileName;
    }
}

public sealed class ImageRunEvidenceService
{
    private static readonly HashSet<string> AllowedImageContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp"
    };

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly CoachDbContext _db;
    private readonly IAttachmentStorage _storage;

    public ImageRunEvidenceService(CoachDbContext db, IAttachmentStorage storage)
    {
        _db = db;
        _storage = storage;
    }

    public async Task<(bool Success, string? Error, ImageRunEvidenceResponse? Response)> CreateImageEvidenceAsync(
        Guid userId,
        string? message,
        string? origin,
        IReadOnlyList<RawInputAttachmentUpload> uploads,
        CancellationToken cancellationToken)
    {
        if (uploads.Count == 0)
        {
            return (false, "At least one image attachment is required.", null);
        }

        foreach (var upload in uploads)
        {
            if (!IsAllowedImage(upload))
            {
                return (false, "Only JPEG, PNG, and WebP image attachments are supported.", null);
            }

            if (upload.Content.CanSeek && upload.Content.Length - upload.Content.Position <= 0)
            {
                return (false, "Image attachments must not be empty.", null);
            }
        }

        var now = DateTimeOffset.UtcNow;
        var rawInput = new RawInput
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SourceType = "image_evidence",
            RawMessage = message ?? string.Empty,
            Origin = DataOrigins.Normalize(origin),
            ReceivedAtUtc = now,
            CorrelationId = Guid.NewGuid(),
            CreatedAtUtc = now
        };

        _db.RawInputs.Add(rawInput);

        var attachmentResponses = new List<RawInputAttachmentResponse>();
        foreach (var upload in uploads)
        {
            var attachmentId = Guid.NewGuid();
            var stored = await _storage.StoreAsync(
                rawInput.Id,
                attachmentId,
                upload.OriginalFileName,
                upload.Content,
                cancellationToken);

            if (stored.SizeBytes <= 0)
            {
                return (false, "Image attachments must not be empty.", null);
            }

            var attachment = new RawInputAttachment
            {
                Id = attachmentId,
                RawInputId = rawInput.Id,
                UserId = userId,
                AttachmentType = "image",
                ContentType = upload.ContentType,
                OriginalFileName = upload.OriginalFileName,
                StorageUri = stored.StorageUri,
                StorageProvider = stored.StorageProvider,
                SizeBytes = stored.SizeBytes,
                Sha256Hash = stored.Sha256Hash,
                CreatedAtUtc = now
            };

            _db.RawInputAttachments.Add(attachment);
            attachmentResponses.Add(new RawInputAttachmentResponse(
                attachment.Id,
                attachment.AttachmentType,
                attachment.ContentType,
                attachment.OriginalFileName,
                attachment.StorageUri,
                attachment.StorageProvider,
                attachment.SizeBytes,
                attachment.Sha256Hash));
        }

        await _db.SaveChangesAsync(cancellationToken);

        var response = new ImageRunEvidenceResponse(
            rawInput.Id,
            rawInput.UserId,
            rawInput.SourceType,
            rawInput.RawMessage,
            rawInput.CorrelationId,
            attachmentResponses);

        return (true, null, response);
    }

    public async Task<(bool Success, string? Error, ProposalResponse? Response)> CreateManualRunProposalAsync(
        Guid rawInputId,
        ManualRunProposalRequest request,
        CancellationToken cancellationToken)
    {
        var rawInput = await _db.RawInputs.SingleOrDefaultAsync(
            x => x.Id == rawInputId && x.UserId == request.UserId,
            cancellationToken);

        if (rawInput is null)
        {
            return (false, "Raw input not found.", null);
        }

        if (rawInput.SourceType != "image_evidence")
        {
            return (false, "Raw input is not image evidence.", null);
        }

        var hasAttachment = await _db.RawInputAttachments.AnyAsync(
            x => x.RawInputId == rawInputId && x.UserId == request.UserId && x.AttachmentType == "image",
            cancellationToken);

        if (!hasAttachment)
        {
            return (false, "Image evidence must include at least one attachment.", null);
        }

        var payload = new LogRunPayload
        {
            DistanceM = request.DistanceM,
            DurationS = request.DurationS,
            EnteredDistance = request.EnteredDistance,
            EnteredDistanceUnit = request.EnteredDistanceUnit,
            EnteredDuration = request.EnteredDuration,
            StartedAtUtc = request.StartedAtUtc,
            AvgHr = request.AvgHr,
            MaxHr = request.MaxHr,
            Rpe = request.Rpe,
            Notes = request.Notes,
            Source = "image_evidence",
            InferredFrom = "manual_stub",
            Confidence = null
        };

        var proposal = new CommandProposal
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            RawInputId = rawInput.Id,
            ToolName = ToolNames.LogRun,
            PayloadJson = JsonSerializer.Serialize(payload, JsonOptions),
            Confidence = null,
            Status = CommandProposalStatus.Proposed,
            ProposedAtUtc = DateTimeOffset.UtcNow
        };

        _db.CommandProposals.Add(proposal);
        await _db.SaveChangesAsync(cancellationToken);

        return (true, null, new ProposalResponse(
            proposal.Id,
            proposal.ToolName,
            proposal.PayloadJson,
            proposal.CanonicalProposalJson,
            proposal.Confidence,
            proposal.PlannerSource,
            proposal.Status.ToString(),
            proposal.ProposedAtUtc,
            proposal.RawInputId));
    }

    private static bool IsAllowedImage(RawInputAttachmentUpload upload)
    {
        if (!AllowedImageContentTypes.Contains(upload.ContentType))
        {
            return false;
        }

        var extension = Path.GetExtension(upload.OriginalFileName);
        return upload.ContentType.ToLowerInvariant() switch
        {
            "image/jpeg" => extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase),
            "image/png" => extension.Equals(".png", StringComparison.OrdinalIgnoreCase),
            "image/webp" => extension.Equals(".webp", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }
}
