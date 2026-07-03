using System.Text.RegularExpressions;

namespace Roadmap80Coach.Api.Application.Conversation;

public sealed class RegexIntentClassifier : IIntentClassifier
{
    private static readonly Regex LogEntryRegex = new(
        @"\b(log|logged|ran|run|weighed|weight|record|breakfast|lunch|dinner|snack|sleep|slept|nap|symptom|note|water|supplement|vitamin|magnesium|creatine|delete|undo|actually|correct|friction|bug|idea)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public IntentResult Classify(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return new IntentResult(IntentType.Unknown, 0.0m, "Message is empty.");
        }

        if (LogEntryRegex.IsMatch(message))
        {
            return new IntentResult(IntentType.LogEntry, 0.90m, "Detected logging intent.");
        }

        return new IntentResult(IntentType.Unknown, 0.40m, "Intent could not be classified.");
    }
}
