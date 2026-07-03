namespace Roadmap80Coach.Domain.Entities;

public static class DataOrigins
{
    public const string RealUser = "real_user";
    public const string SmokeTest = "smoke_test";
    public const string DevSeed = "dev_seed";
    public const string CodexTest = "codex_test";

    public static string Normalize(string? origin)
    {
        return origin?.Trim().ToLowerInvariant() switch
        {
            SmokeTest => SmokeTest,
            DevSeed => DevSeed,
            CodexTest => CodexTest,
            _ => RealUser
        };
    }
}
