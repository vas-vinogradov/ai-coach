using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Application.Cleanup;

public sealed class DataCleanupService
{
    public const string ConfirmationText = "delete non-real data";

    private readonly CoachDbContext _db;

    public DataCleanupService(CoachDbContext db)
    {
        _db = db;
    }

    public async Task<(bool Success, string? Error, CleanupNonRealDataResponse? Response)> DeleteNonRealDataAsync(
        string? confirmText,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(confirmText, ConfirmationText, StringComparison.Ordinal))
        {
            return (false, $"Confirmation text must be '{ConfirmationText}'.", null);
        }

        var weightLogs = await _db.WeightLogs.Where(x => x.Origin != DataOrigins.RealUser).ToListAsync(cancellationToken);
        var runLogs = await _db.RunLogs.Where(x => x.Origin != DataOrigins.RealUser).ToListAsync(cancellationToken);
        var mealLogs = await _db.MealLogs.Where(x => x.Origin != DataOrigins.RealUser).ToListAsync(cancellationToken);
        var captureLogs = await _db.CaptureLogs.Where(x => x.Origin != DataOrigins.RealUser).ToListAsync(cancellationToken);
        var rawInputIds = await _db.RawInputs
            .Where(x => x.Origin != DataOrigins.RealUser)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        var attachments = await _db.RawInputAttachments
            .Where(x => rawInputIds.Contains(x.RawInputId))
            .ToListAsync(cancellationToken);
        var proposals = await _db.CommandProposals
            .Where(x => x.RawInputId != null && rawInputIds.Contains(x.RawInputId.Value))
            .ToListAsync(cancellationToken);
        var rawInputs = await _db.RawInputs
            .Where(x => rawInputIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        _db.WeightLogs.RemoveRange(weightLogs);
        _db.RunLogs.RemoveRange(runLogs);
        _db.MealLogs.RemoveRange(mealLogs);
        _db.CaptureLogs.RemoveRange(captureLogs);
        _db.RawInputAttachments.RemoveRange(attachments);
        _db.CommandProposals.RemoveRange(proposals);
        _db.RawInputs.RemoveRange(rawInputs);

        await _db.SaveChangesAsync(cancellationToken);

        return (true, null, new CleanupNonRealDataResponse(
            weightLogs.Count,
            runLogs.Count,
            mealLogs.Count,
            captureLogs.Count,
            attachments.Count,
            proposals.Count,
            rawInputs.Count));
    }
}
