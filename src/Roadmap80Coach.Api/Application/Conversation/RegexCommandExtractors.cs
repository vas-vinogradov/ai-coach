using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Tools;

namespace Roadmap80Coach.Api.Application.Conversation;

public sealed class LogWeightCommandExtractor : ICommandExtractor
{
    private static readonly Regex WeightRegex = new(
        @"(?<value>\d{2,3}(?:[\.,]\d{1,2})?)\s*(?<unit>kg|lb|lbs)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex BareWeightRegex = new(
        @"\b(?:log\s+)?(?:weight|weighed)\s*(?<value>\d{2,3}(?:[\.,]\d{1,2})?)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string ToolName => ToolNames.LogWeight;

    public CommandExtraction? TryExtract(string message, DateTimeOffset nowUtc)
    {
        var match = WeightRegex.Match(message);
        var defaultedUnit = false;
        if (!match.Success)
        {
            match = BareWeightRegex.Match(message);
            if (!match.Success)
            {
                return null;
            }

            defaultedUnit = true;
        }

        var valueText = match.Groups["value"].Value.Replace(',', '.');
        if (!decimal.TryParse(valueText, NumberStyles.Number, CultureInfo.InvariantCulture, out var enteredValue))
        {
            return null;
        }

        var unit = defaultedUnit ? "kg" : match.Groups["unit"].Value.ToLowerInvariant();
        var canonicalUnit = unit is "lb" or "lbs" ? "lb" : "kg";
        var weightKg = canonicalUnit == "kg"
            ? enteredValue
            : decimal.Round(enteredValue * 0.45359237m, 3, MidpointRounding.AwayFromZero);

        var payload = new LogWeightPayload
        {
            MeasuredAtUtc = nowUtc,
            EnteredValue = enteredValue,
            EnteredUnit = canonicalUnit,
            WeightKg = weightKg
        };

        return new CommandExtraction(
            ToolName,
            JsonSerializer.Serialize(payload, JsonOptions),
            0.90m,
            "Extracted log weight command.");
    }
}

public sealed class LogRunCommandExtractor : ICommandExtractor
{
    private static readonly Regex RunDistanceRegex = new(
        @"(?<distance>\d+(?:[\.,]\d+)?)\s*(?<unit>miles?|mi|kilometers?|km|meters?|m)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RunDurationClockRegex = new(
        @"\b(?<clock>\d{1,2}:\d{2}(?::\d{2})?)\b",
        RegexOptions.Compiled);
    private static readonly Regex RunDurationTextRegex = new(
        @"(?:\bin\s+)?(?<value>\d+(?:[\.,]\d+)?)\s*(?<unit>hours?|hrs?|hr|minutes?|mins?|min|seconds?|secs?|sec)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AvgHrRegex = new(
        @"\bavg\s*hr\s*(?<value>\d{2,3})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex MaxHrRegex = new(
        @"\bmax\s*hr\s*(?<value>\d{2,3})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RpeRegex = new(
        @"\brpe\s*(?<value>\d{1,2})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string ToolName => ToolNames.LogRun;

    public CommandExtraction? TryExtract(string message, DateTimeOffset nowUtc)
    {
        var distanceMatch = RunDistanceRegex.Match(message);
        if (!distanceMatch.Success)
        {
            return null;
        }

        var distanceText = distanceMatch.Groups["distance"].Value.Replace(',', '.');
        if (!decimal.TryParse(distanceText, NumberStyles.Number, CultureInfo.InvariantCulture, out var enteredDistance))
        {
            return null;
        }

        var enteredDistanceUnit = NormalizeDistanceUnit(distanceMatch.Groups["unit"].Value);
        if (enteredDistanceUnit is null)
        {
            return null;
        }

        var distanceM = ConvertDistanceToMeters(enteredDistance, enteredDistanceUnit);
        if (distanceM <= 0)
        {
            return null;
        }

        var (durationS, enteredDuration) = TryExtractDuration(message);
        if (durationS <= 0 || string.IsNullOrWhiteSpace(enteredDuration))
        {
            return null;
        }

        var payload = new LogRunPayload
        {
            DistanceM = distanceM,
            DurationS = durationS,
            EnteredDistance = enteredDistance,
            EnteredDistanceUnit = enteredDistanceUnit,
            EnteredDuration = enteredDuration,
            StartedAtUtc = nowUtc,
            AvgHr = TryParseMetric(AvgHrRegex, message),
            MaxHr = TryParseMetric(MaxHrRegex, message),
            Rpe = TryParseMetric(RpeRegex, message),
            Notes = null,
            Source = "chat",
            InferredFrom = "rule_based_text",
            Confidence = 0.90m
        };

        return new CommandExtraction(
            ToolName,
            JsonSerializer.Serialize(payload, JsonOptions),
            0.90m,
            "Extracted log run command.");
    }

    private static string? NormalizeDistanceUnit(string unit)
    {
        var normalized = unit.ToLowerInvariant();
        return normalized switch
        {
            "mile" or "miles" or "mi" => "mi",
            "kilometer" or "kilometers" or "km" => "km",
            "meter" or "meters" or "m" => "m",
            _ => null
        };
    }

    private static int ConvertDistanceToMeters(decimal enteredDistance, string unit)
    {
        return unit switch
        {
            "mi" => (int)decimal.Round(enteredDistance * 1609.344m, MidpointRounding.AwayFromZero),
            "km" => (int)decimal.Round(enteredDistance * 1000m, MidpointRounding.AwayFromZero),
            "m" => (int)decimal.Round(enteredDistance, MidpointRounding.AwayFromZero),
            _ => 0
        };
    }

    private static (int DurationS, string EnteredDuration) TryExtractDuration(string message)
    {
        var clockMatch = RunDurationClockRegex.Match(message);
        if (clockMatch.Success)
        {
            var clock = clockMatch.Groups["clock"].Value;
            var parts = clock.Split(':');
            if (parts.Length == 2
                && int.TryParse(parts[0], out var minutes)
                && int.TryParse(parts[1], out var secondsPart))
            {
                return (minutes * 60 + secondsPart, clock);
            }

            if (parts.Length == 3
                && int.TryParse(parts[0], out var hours)
                && int.TryParse(parts[1], out minutes)
                && int.TryParse(parts[2], out var secondsClock))
            {
                return (hours * 3600 + minutes * 60 + secondsClock, clock);
            }
        }

        var textMatch = RunDurationTextRegex.Match(message);
        if (!textMatch.Success)
        {
            return (0, string.Empty);
        }

        var valueText = textMatch.Groups["value"].Value.Replace(',', '.');
        if (!decimal.TryParse(valueText, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
        {
            return (0, string.Empty);
        }

        var unit = textMatch.Groups["unit"].Value.ToLowerInvariant();
        var seconds = unit switch
        {
            "hour" or "hours" or "hr" or "hrs" => (int)decimal.Round(value * 3600m, MidpointRounding.AwayFromZero),
            "minute" or "minutes" or "min" or "mins" => (int)decimal.Round(value * 60m, MidpointRounding.AwayFromZero),
            "second" or "seconds" or "sec" or "secs" => (int)decimal.Round(value, MidpointRounding.AwayFromZero),
            _ => 0
        };

        return seconds <= 0
            ? (0, string.Empty)
            : (seconds, textMatch.Value.Trim());
    }

    private static int? TryParseMetric(Regex regex, string message)
    {
        var match = regex.Match(message);
        if (!match.Success)
        {
            return null;
        }

        return int.TryParse(match.Groups["value"].Value, out var value) ? value : null;
    }
}

public sealed class LogMealCommandExtractor : ICommandExtractor
{
    private static readonly Regex MealStartRegex = new(
        @"^\s*(?:log\s+)?(?<type>breakfast|lunch|dinner|snack)\b\s*:?\s*(?<details>.*)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CaloriesRegex = new(
        @"\b(?<value>\d{2,5})\s*(?:kcal|calories|cals|cal)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ProteinRegex = BuildMacroRegex("protein");
    private static readonly Regex CarbsRegex = BuildMacroRegex("carbs?");
    private static readonly Regex FatRegex = BuildMacroRegex("fat");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string ToolName => ToolNames.LogMeal;

    public CommandExtraction? TryExtract(string message, DateTimeOffset nowUtc)
    {
        var mealMatch = MealStartRegex.Match(message);
        if (!mealMatch.Success)
        {
            return null;
        }

        var mealType = mealMatch.Groups["type"].Value.ToLowerInvariant();
        var details = mealMatch.Groups["details"].Value.Trim();
        if (string.IsNullOrWhiteSpace(details))
        {
            return null;
        }

        var caloriesKcal = TryParseCalories(details);
        var proteinG = TryParseDecimalMetric(ProteinRegex, details);
        var carbsG = TryParseDecimalMetric(CarbsRegex, details);
        var fatG = TryParseDecimalMetric(FatRegex, details);
        var description = BuildDescription(details);

        var payload = new LogMealPayload
        {
            MealAtUtc = nowUtc,
            MealType = mealType,
            Description = description,
            CaloriesKcal = caloriesKcal,
            ProteinG = proteinG,
            CarbsG = carbsG,
            FatG = fatG,
            Source = "chat",
            InferredFrom = "rule_based_text",
            Confidence = 0.85m,
            Notes = null
        };

        return new CommandExtraction(
            ToolName,
            JsonSerializer.Serialize(payload, JsonOptions),
            0.85m,
            "Extracted log meal command.");
    }

    private static Regex BuildMacroRegex(string macroName)
    {
        return new Regex(
            @$"\b{macroName}\s*(?<value>\d+(?:[\.,]\d+)?)\s*g\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
    }

    private static int? TryParseCalories(string details)
    {
        var match = CaloriesRegex.Match(details);
        if (!match.Success)
        {
            return null;
        }

        return int.TryParse(match.Groups["value"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private static decimal? TryParseDecimalMetric(Regex regex, string details)
    {
        var match = regex.Match(details);
        if (!match.Success)
        {
            return null;
        }

        var valueText = match.Groups["value"].Value.Replace(',', '.');
        return decimal.TryParse(valueText, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private static string BuildDescription(string details)
    {
        var description = CaloriesRegex.Replace(details, string.Empty);
        description = ProteinRegex.Replace(description, string.Empty);
        description = CarbsRegex.Replace(description, string.Empty);
        description = FatRegex.Replace(description, string.Empty);
        description = Regex.Replace(description, @"\s*,\s*", ", ").Trim(' ', ',', ';', '-');
        description = Regex.Replace(description, @"\s{2,}", " ").Trim();

        return string.IsNullOrWhiteSpace(description)
            ? details
            : description;
    }
}

public sealed class LogCaptureCommandExtractor : ICommandExtractor
{
    private static readonly Regex WaterRegex = new(
        @"\b(?:log\s+)?(?:water|drank)\s*(?<amount>\d+(?:[\.,]\d+)?)?\s*(?<unit>oz|ounces|ml|l|liters?)?\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SleepRegex = new(
        @"\b(?:log\s+)?(?<type>sleep|slept|nap|napped)\b(?<details>.*)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SymptomRegex = new(
        @"\b(?:log\s+)?symptom\s*:?\s*(?<details>.+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex NoteRegex = new(
        @"\b(?:log\s+)?note\s*:?\s*(?<details>.+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SupplementRegex = new(
        @"\b(?:log\s+)?(?:supplement|took)\s*:?\s*(?<details>.+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DurationRegex = new(
        @"(?<amount>\d+(?:[\.,]\d+)?)\s*(?<unit>hours?|hrs?|hr|minutes?|mins?|min)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string ToolName => ToolNames.LogCapture;

    public CommandExtraction? TryExtract(string message, DateTimeOffset nowUtc)
    {
        var payload = TryBuildWater(message, nowUtc)
            ?? TryBuildSleep(message, nowUtc)
            ?? TryBuildSymptom(message, nowUtc)
            ?? TryBuildNote(message, nowUtc)
            ?? TryBuildSupplement(message, nowUtc);

        return payload is null
            ? null
            : new CommandExtraction(ToolName, JsonSerializer.Serialize(payload, JsonOptions), payload.Confidence ?? 0.80m, "Extracted capture command.");
    }

    private static LogCapturePayload? TryBuildWater(string message, DateTimeOffset nowUtc)
    {
        var match = WaterRegex.Match(message);
        if (!match.Success || !message.Contains("water", StringComparison.OrdinalIgnoreCase) && !message.Contains("drank", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var (amount, unit) = ParseAmountUnit(match);
        return new LogCapturePayload
        {
            EntryType = "water",
            OccurredAtUtc = nowUtc,
            Title = "Water",
            Details = amount is null ? "Water" : $"{amount:0.###} {unit}",
            Amount = amount,
            Unit = unit,
            Confidence = 0.82m
        };
    }

    private static LogCapturePayload? TryBuildSleep(string message, DateTimeOffset nowUtc)
    {
        var match = SleepRegex.Match(message);
        if (!match.Success)
        {
            return null;
        }

        var rawType = match.Groups["type"].Value.ToLowerInvariant();
        var entryType = rawType is "nap" or "napped" ? "nap" : "sleep";
        var details = match.Groups["details"].Value.Trim(' ', ':', '-');
        var duration = DurationRegex.Match(message);
        var (amount, unit) = duration.Success ? ParseAmountUnit(duration) : (null, null);

        return new LogCapturePayload
        {
            EntryType = entryType,
            OccurredAtUtc = nowUtc,
            Title = entryType == "nap" ? "Nap" : "Sleep",
            Details = string.IsNullOrWhiteSpace(details) ? (entryType == "nap" ? "Nap" : "Sleep") : details,
            Amount = amount,
            Unit = unit,
            Confidence = 0.80m
        };
    }

    private static LogCapturePayload? TryBuildSymptom(string message, DateTimeOffset nowUtc)
    {
        var match = SymptomRegex.Match(message);
        return match.Success
            ? BuildTextPayload("symptom", "Symptom", match.Groups["details"].Value, nowUtc, 0.82m)
            : null;
    }

    private static LogCapturePayload? TryBuildNote(string message, DateTimeOffset nowUtc)
    {
        var match = NoteRegex.Match(message);
        return match.Success
            ? BuildTextPayload("note", "Note", match.Groups["details"].Value, nowUtc, 0.82m)
            : null;
    }

    private static LogCapturePayload? TryBuildSupplement(string message, DateTimeOffset nowUtc)
    {
        var match = SupplementRegex.Match(message);
        return match.Success
            ? BuildTextPayload("supplement", "Supplement", match.Groups["details"].Value, nowUtc, 0.82m)
            : null;
    }

    private static LogCapturePayload? BuildTextPayload(string entryType, string title, string details, DateTimeOffset nowUtc, decimal confidence)
    {
        details = details.Trim();
        if (string.IsNullOrWhiteSpace(details))
        {
            return null;
        }

        return new LogCapturePayload
        {
            EntryType = entryType,
            OccurredAtUtc = nowUtc,
            Title = title,
            Details = details,
            Confidence = confidence
        };
    }

    private static (decimal? Amount, string? Unit) ParseAmountUnit(Match match)
    {
        if (!decimal.TryParse(match.Groups["amount"].Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
        {
            return (null, null);
        }

        var unit = match.Groups["unit"].Success ? match.Groups["unit"].Value.ToLowerInvariant() : null;
        return (amount, unit);
    }
}

public sealed class LogFrictionCommandExtractor : ICommandExtractor
{
    private static readonly Regex FrictionRegex = new(
        @"^\s*(?<type>friction|bug|idea)\s*:\s*(?<description>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public string ToolName => ToolNames.LogFriction;

    public CommandExtraction? TryExtract(string message, DateTimeOffset nowUtc)
    {
        var match = FrictionRegex.Match(message);
        if (!match.Success)
        {
            return null;
        }

        var type = match.Groups["type"].Value.ToLowerInvariant();
        var description = match.Groups["description"].Value.Trim();
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var payload = new LogFrictionPayload
        {
            Type = type,
            Title = BuildTitle(description),
            Description = description,
            Area = InferArea(description),
            Severity = type == "bug" ? "high" : "medium"
        };

        return new CommandExtraction(
            ToolName,
            JsonSerializer.Serialize(payload, JsonOptions),
            0.86m,
            "Extracted friction log command.");
    }

    private static string BuildTitle(string description)
    {
        return description.Length <= 80 ? description : description[..80].TrimEnd();
    }

    private static string InferArea(string description)
    {
        var text = description.ToLowerInvariant();
        if (text.Contains("proposal", StringComparison.Ordinal) || text.Contains("confirm", StringComparison.Ordinal)) return "proposals";
        if (text.Contains("meal", StringComparison.Ordinal) || text.Contains("food", StringComparison.Ordinal)) return "meals";
        if (text.Contains("water", StringComparison.Ordinal)) return "capture";
        if (text.Contains("recent", StringComparison.Ordinal) || text.Contains("timeline", StringComparison.Ordinal)) return "recent";
        if (text.Contains("chat", StringComparison.Ordinal)) return "chat";
        return "general";
    }
}

public sealed class DeleteLastEntryCommandExtractor : ICommandExtractor
{
    private static readonly Regex DeleteRegex = new(
        @"\b(?:delete|undo)\s+(?:last\s+|today'?s\s+)?(?<type>weight|run|meal|breakfast|lunch|dinner|snack|sleep|nap|symptom|note|water|supplement)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string ToolName => ToolNames.DeleteEntry;

    public CommandExtraction? TryExtract(string message, DateTimeOffset nowUtc)
    {
        var match = DeleteRegex.Match(message);
        if (!match.Success)
        {
            return null;
        }

        var payload = new DeleteEntryPayload
        {
            EntryType = match.Groups["type"].Value.ToLowerInvariant()
        };

        return new CommandExtraction(ToolName, JsonSerializer.Serialize(payload, JsonOptions), 0.78m, "Extracted delete last entry command.");
    }
}

public sealed class UpdateLastEntryCommandExtractor : ICommandExtractor
{
    private static readonly Regex ActuallyRegex = new(
        @"\b(?:actually|correct)\s+(?<type>weight|run|meal|breakfast|lunch|dinner|snack|sleep|nap|symptom|note|water|supplement)\s+(?:was|is|to)?\s*(?<details>.+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex UpdateRegex = new(
        @"\bupdate\s+(?:the\s+)?(?:last\s+)?(?<type>weight|run|meal|breakfast|lunch|dinner|snack|sleep|nap|symptom|note|water|supplement)\s+(?<details>.+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AddNotesRegex = new(
        @"\badd\s+notes?\s+to\s+(?:the\s+)?(?:last\s+)?(?<type>weight|run|meal|breakfast|lunch|dinner|snack|sleep|nap|symptom|note|water|supplement)\s*(?<details>.+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex WeightRegex = new(
        @"(?<value>\d{2,3}(?:[\.,]\d{1,2})?)\s*(?:kg|kilograms?)?\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DistanceRegex = new(
        @"(?<value>\d+(?:[\.,]\d+)?)\s*(?:miles?|mi)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CaloriesRegex = new(
        @"(?<value>\d{2,5})\s*(?:kcal|calories|cals|cal)?\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AmountRegex = new(
        @"(?<amount>\d+(?:[\.,]\d+)?)\s*(?<unit>oz|ounces|ml|l|liters?|hours?|hrs?|hr|minutes?|mins?|min)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex HrRegex = new(
        @"\bhr\s*(?:was\s*)?(?:around\s*)?(?<avg>\d{2,3})(?:.*?[~]\s*(?<max>\d{2,3}))?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AvgHrRegex = new(
        @"\bavg\s*hr\s*(?<value>\d{2,3})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex MaxHrRegex = new(
        @"\bmax\s*hr\s*(?<value>\d{2,3})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RpeRegex = new(
        @"\brpe\s*(?<value>\d{1,2})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string ToolName => ToolNames.UpdateEntry;

    public CommandExtraction? TryExtract(string message, DateTimeOffset nowUtc)
    {
        var match = ActuallyRegex.Match(message);
        if (!match.Success)
        {
            match = UpdateRegex.Match(message);
        }

        if (!match.Success)
        {
            match = AddNotesRegex.Match(message);
        }

        if (!match.Success)
        {
            return null;
        }

        var entryType = match.Groups["type"].Value.ToLowerInvariant();
        var normalizedEntryType = entryType is "breakfast" or "lunch" or "dinner" or "snack" ? "meal" : entryType;
        var details = match.Groups["details"].Value.Trim();
        var payload = new UpdateEntryPayload
        {
            EntryType = normalizedEntryType,
            Details = details
        };

        if (normalizedEntryType == "weight")
        {
            var weightMatch = WeightRegex.Match(details);
            if (!weightMatch.Success || !decimal.TryParse(weightMatch.Groups["value"].Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var weightKg))
            {
                return null;
            }

            payload.WeightKg = weightKg;
        }
        else if (normalizedEntryType == "run")
        {
            if (RequiresAiRunUpdate(details))
            {
                return null;
            }

            var distanceMatch = DistanceRegex.Match(details);
            if (distanceMatch.Success
                && LooksLikeDistanceCorrection(details)
                && decimal.TryParse(distanceMatch.Groups["value"].Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var distanceMi))
            {
                payload.DistanceMi = distanceMi;
            }

            payload.AvgHr = TryParseMetric(AvgHrRegex, details);
            payload.MaxHr = TryParseMetric(MaxHrRegex, details);
            var hrMatch = HrRegex.Match(details);
            if (hrMatch.Success)
            {
                payload.AvgHr ??= TryParseInt(hrMatch.Groups["avg"].Value);
                payload.MaxHr ??= TryParseInt(hrMatch.Groups["max"].Value);
            }

            payload.Rpe = TryParseMetric(RpeRegex, details);
            if (!string.IsNullOrWhiteSpace(details) && ContainsNoteCue(message, details))
            {
                payload.Notes = CleanRunNotes(details);
            }

            if (payload.DistanceMi is null
                && payload.AvgHr is null
                && payload.MaxHr is null
                && payload.Rpe is null
                && string.IsNullOrWhiteSpace(payload.Notes))
            {
                return null;
            }
        }
        else if (normalizedEntryType == "meal")
        {
            var caloriesMatch = CaloriesRegex.Match(details);
            if (!caloriesMatch.Success || !int.TryParse(caloriesMatch.Groups["value"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var calories))
            {
                return null;
            }

            payload.CaloriesKcal = calories;
        }

        var amountMatch = AmountRegex.Match(details);
        decimal? amount = null;
        string? unit = null;
        if (amountMatch.Success && decimal.TryParse(amountMatch.Groups["amount"].Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
        {
            amount = parsed;
            unit = amountMatch.Groups["unit"].Value.ToLowerInvariant();
        }

        payload.Amount = amount;
        payload.Unit = unit;

        return new CommandExtraction(ToolName, JsonSerializer.Serialize(payload, JsonOptions), 0.72m, "Extracted update last entry command.");
    }

    private static bool RequiresAiRunUpdate(string details)
    {
        return details.Contains("speed", StringComparison.OrdinalIgnoreCase)
            || details.Contains("mph", StringComparison.OrdinalIgnoreCase)
            || details.Contains("pace", StringComparison.OrdinalIgnoreCase)
            || details.Contains("final", StringComparison.OrdinalIgnoreCase)
            || details.Contains("last part", StringComparison.OrdinalIgnoreCase);
    }

    private static bool LooksLikeDistanceCorrection(string details)
    {
        var normalized = details.Trim().ToLowerInvariant();
        return !normalized.Contains("note", StringComparison.Ordinal)
            && !normalized.Contains("speed", StringComparison.Ordinal)
            && !normalized.Contains("pace", StringComparison.Ordinal)
            && (char.IsDigit(normalized[0])
                || normalized.Contains("distance", StringComparison.Ordinal)
                || normalized.Contains("was", StringComparison.Ordinal)
                || normalized.Contains("to ", StringComparison.Ordinal));
    }

    private static bool ContainsNoteCue(string message, string details)
    {
        return message.Contains("note", StringComparison.OrdinalIgnoreCase)
            || details.Contains("note", StringComparison.OrdinalIgnoreCase)
            || details.Contains("speed", StringComparison.OrdinalIgnoreCase)
            || details.Contains("pace", StringComparison.OrdinalIgnoreCase);
    }

    private static string CleanRunNotes(string details)
    {
        var cleaned = Regex.Replace(details, @"^\s*(?:with\s+)?notes?\s*[-:]?\s*", string.Empty, RegexOptions.IgnoreCase);
        return cleaned.Trim();
    }

    private static int? TryParseMetric(Regex regex, string details)
    {
        var match = regex.Match(details);
        return match.Success ? TryParseInt(match.Groups["value"].Value) : null;
    }

    private static int? TryParseInt(string value)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;
    }
}
