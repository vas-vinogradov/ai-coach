namespace Roadmap80Coach.Api.Contracts;

public sealed record CleanupNonRealDataRequest(string ConfirmText);

public sealed record CleanupNonRealDataResponse(
    int WeightLogsDeleted,
    int RunLogsDeleted,
    int MealLogsDeleted,
    int CaptureLogsDeleted,
    int RawInputAttachmentsDeleted,
    int CommandProposalsDeleted,
    int RawInputsDeleted);
