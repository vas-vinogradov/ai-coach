using System.Globalization;
using System.Text.Json;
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
