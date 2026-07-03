using System.Text.Json;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Tools;

namespace Roadmap80Coach.Api.Application.Conversation;

public static class CapabilityIds
{
    public const string LogWeight = "weight.log";
    public const string LogRun = "run.log";
    public const string CreateRun = "run.create";
    public const string LogMeal = "meal.log";
    public const string LogCapture = "capture.log";
    public const string LogFriction = "friction.log";
    public const string UpdateEntry = "entry.update";
    public const string UpdateRun = "run.update";
    public const string DeleteEntry = "entry.delete";
}

public sealed record CapabilityDefinition(
    string Capability,
    string ToolName,
    string Description,
    IReadOnlyList<string> Targets);

public interface ICapabilityRegistry
{
    IReadOnlyList<CapabilityDefinition> All { get; }
    CapabilityDefinition? Find(string capability);
}

public sealed class CapabilityRegistry : ICapabilityRegistry
{
    private static readonly CapabilityDefinition[] Definitions =
    {
        new(CapabilityIds.LogWeight, ToolNames.LogWeight, "Log a body weight measurement.", new[] { "new weight" }),
        new(CapabilityIds.LogRun, ToolNames.LogRun, "Log a completed run.", new[] { "new run" }),
        new(CapabilityIds.CreateRun, ToolNames.LogRun, "Log a completed run.", new[] { "new run" }),
        new(CapabilityIds.LogMeal, ToolNames.LogMeal, "Log a meal or snack.", new[] { "new meal" }),
        new(CapabilityIds.LogCapture, ToolNames.LogCapture, "Log a non-meal capture item such as sleep, water, symptoms, supplements, or notes.", new[] { "new capture" }),
        new(CapabilityIds.LogFriction, ToolNames.LogFriction, "Log product friction, bug reports, or ideas.", new[] { "new friction item" }),
        new(CapabilityIds.UpdateEntry, ToolNames.UpdateEntry, "Update or add notes to an existing entry.", new[] { "last weight", "last run", "last meal", "last capture", "specific entry" }),
        new(CapabilityIds.UpdateRun, ToolNames.UpdateEntry, "Update or add notes to the last or specified run.", new[] { "last run", "specific run" }),
        new(CapabilityIds.DeleteEntry, ToolNames.DeleteEntry, "Delete an existing entry.", new[] { "last weight", "last run", "last meal", "last capture", "specific entry" })
    };

    public IReadOnlyList<CapabilityDefinition> All => Definitions;

    public CapabilityDefinition? Find(string capability)
    {
        return Definitions.FirstOrDefault(x => string.Equals(x.Capability, capability, StringComparison.Ordinal));
    }
}

public sealed record CanonicalProposal(
    string Capability,
    string? Target,
    JsonElement StructuredFields,
    string? Narrative,
    IReadOnlyList<string> UnmappedInformation,
    IReadOnlyList<string> ClarificationQuestions,
    decimal Confidence,
    string PlannerSource);

public sealed record ExtractionResult(
    IReadOnlyList<CanonicalProposal> Proposals,
    IReadOnlyList<string> ClarificationQuestions,
    decimal Confidence,
    string PlannerSource);

public interface ICanonicalProposalMapper
{
    PlannedCommand? TryMap(CanonicalProposal proposal);
}

public sealed class CanonicalProposalMapper : ICanonicalProposalMapper
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ICapabilityRegistry _capabilityRegistry;

    public CanonicalProposalMapper(ICapabilityRegistry capabilityRegistry)
    {
        _capabilityRegistry = capabilityRegistry;
    }

    public PlannedCommand? TryMap(CanonicalProposal proposal)
    {
        var capability = _capabilityRegistry.Find(proposal.Capability);
        if (capability is null)
        {
            return null;
        }

        var payload = BuildPayload(proposal, capability.ToolName);
        if (payload is null)
        {
            return null;
        }

        var canonicalJson = JsonSerializer.Serialize(proposal, JsonOptions);
        return new PlannedCommand(
            capability.ToolName,
            JsonSerializer.Serialize(payload, JsonOptions),
            proposal.Confidence,
            $"Mapped canonical capability {proposal.Capability}.",
            proposal.PlannerSource,
            canonicalJson);
    }

    private static object? BuildPayload(CanonicalProposal proposal, string toolName)
    {
        return toolName switch
        {
            ToolNames.LogWeight => BuildWeightPayload(proposal),
            ToolNames.LogRun => EnrichRunPayload(Deserialize<LogRunPayload>(proposal), proposal),
            ToolNames.LogMeal => BuildMealPayload(proposal),
            ToolNames.LogCapture => EnrichCapturePayload(Deserialize<LogCapturePayload>(proposal), proposal),
            ToolNames.LogFriction => EnrichFrictionPayload(Deserialize<LogFrictionPayload>(proposal), proposal),
            ToolNames.UpdateEntry => EnrichUpdatePayload(Deserialize<UpdateEntryPayload>(proposal) ?? new UpdateEntryPayload(), proposal),
            ToolNames.DeleteEntry => EnrichDeletePayload(Deserialize<DeleteEntryPayload>(proposal) ?? new DeleteEntryPayload(), proposal),
            _ => null
        };
    }

    private static T? Deserialize<T>(CanonicalProposal proposal)
        where T : class
    {
        if (proposal.StructuredFields.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return null;
        }

        try
        {
            return proposal.StructuredFields.Deserialize<T>(JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static LogRunPayload? EnrichRunPayload(LogRunPayload? payload, CanonicalProposal proposal)
    {
        if (payload is null)
        {
            return null;
        }

        payload.Notes = MergeText(payload.Notes, proposal.Narrative, proposal.UnmappedInformation);
        return payload;
    }

    private static LogWeightPayload? BuildWeightPayload(CanonicalProposal proposal)
    {
        if (proposal.StructuredFields.ValueKind is not JsonValueKind.Object)
        {
            return null;
        }

        var measuredAtUtc = DateTimeOffset.UtcNow;
        var measuredAtText = ExtractStructuredString(proposal.StructuredFields, "measuredAtUtc");
        if (!string.IsNullOrWhiteSpace(measuredAtText) && DateTimeOffset.TryParse(measuredAtText, out var parsedMeasuredAtUtc))
        {
            measuredAtUtc = parsedMeasuredAtUtc;
        }

        var enteredUnit = ExtractStructuredString(proposal.StructuredFields, "enteredUnit") ?? "kg";
        if (!TryGetDecimal(proposal.StructuredFields, "enteredValue", out var enteredValue))
        {
            return null;
        }

        var weightKg = TryGetDecimal(proposal.StructuredFields, "weightKg", out var structuredWeightKg)
            ? structuredWeightKg
            : enteredUnit.Equals("lb", StringComparison.OrdinalIgnoreCase)
                ? decimal.Round(enteredValue * 0.45359237m, 3)
                : enteredValue;

        return new LogWeightPayload
        {
            MeasuredAtUtc = measuredAtUtc,
            EnteredValue = enteredValue,
            EnteredUnit = enteredUnit.Trim().ToLowerInvariant(),
            WeightKg = weightKg
        };
    }

    private static LogMealPayload? EnrichMealPayload(LogMealPayload? payload, CanonicalProposal proposal)
    {
        if (payload is null)
        {
            return null;
        }

        payload.Notes = MergeText(payload.Notes, proposal.Narrative, proposal.UnmappedInformation);
        return payload;
    }

    private static LogMealPayload? BuildMealPayload(CanonicalProposal proposal)
    {
        if (proposal.StructuredFields.ValueKind is not JsonValueKind.Object)
        {
            return null;
        }

        var mealAtUtc = DateTimeOffset.UtcNow;
        var mealAtText = ExtractStructuredString(proposal.StructuredFields, "mealAtUtc");
        if (!string.IsNullOrWhiteSpace(mealAtText) && DateTimeOffset.TryParse(mealAtText, out var parsedMealAtUtc))
        {
            mealAtUtc = parsedMealAtUtc;
        }

        return new LogMealPayload
        {
            MealAtUtc = mealAtUtc,
            MealType = ExtractStructuredString(proposal.StructuredFields, "mealType") ?? string.Empty,
            Description = ExtractStructuredString(proposal.StructuredFields, "description") ?? string.Empty,
            CaloriesKcal = TryGetInt(proposal.StructuredFields, "caloriesKcal", out var caloriesKcal) ? caloriesKcal : null,
            ProteinG = TryGetDecimal(proposal.StructuredFields, "proteinG", out var proteinG) ? proteinG : null,
            CarbsG = TryGetDecimal(proposal.StructuredFields, "carbsG", out var carbsG) ? carbsG : null,
            FatG = TryGetDecimal(proposal.StructuredFields, "fatG", out var fatG) ? fatG : null,
            Source = ExtractStructuredString(proposal.StructuredFields, "source") ?? "chat",
            InferredFrom = ExtractStructuredString(proposal.StructuredFields, "inferredFrom") ?? "ai_assisted_text",
            Confidence = TryGetDecimal(proposal.StructuredFields, "confidence", out var confidence) ? confidence : proposal.Confidence,
            Notes = MergeText(ExtractStructuredString(proposal.StructuredFields, "notes"), proposal.Narrative, proposal.UnmappedInformation)
        };
    }

    private static LogCapturePayload? EnrichCapturePayload(LogCapturePayload? payload, CanonicalProposal proposal)
    {
        if (payload is null)
        {
            return null;
        }

        payload.Details = MergeText(payload.Details, proposal.Narrative, proposal.UnmappedInformation) ?? payload.Details;
        return payload;
    }

    private static LogFrictionPayload? EnrichFrictionPayload(LogFrictionPayload? payload, CanonicalProposal proposal)
    {
        if (payload is null)
        {
            return null;
        }

        payload.Description = MergeText(payload.Description, proposal.Narrative, proposal.UnmappedInformation) ?? payload.Description;
        return payload;
    }

    private static UpdateEntryPayload? EnrichUpdatePayload(UpdateEntryPayload payload, CanonicalProposal proposal)
    {
        payload.EntryType = NormalizeEntryType(FirstNonBlank(payload.EntryType, proposal.Target));
        if (string.IsNullOrWhiteSpace(payload.EntryType))
        {
            return null;
        }

        var preservedText = MergeText(payload.Notes, payload.Details, ExtractStructuredString(proposal.StructuredFields, "narrative"), proposal.Narrative, proposal.UnmappedInformation);
        if (payload.EntryType == "run")
        {
            payload.DistanceMi ??= ExtractStructuredRunDistanceMi(proposal);
            payload.Notes = preservedText;
        }
        else
        {
            payload.Details = preservedText ?? payload.Details;
        }

        return payload;
    }

    private static decimal? ExtractStructuredRunDistanceMi(CanonicalProposal proposal)
    {
        if (TryGetDecimal(proposal.StructuredFields, "distanceMi", out var distanceMi))
        {
            return distanceMi;
        }

        if (TryGetDecimal(proposal.StructuredFields, "enteredDistance", out var enteredDistance)
            && (!proposal.StructuredFields.TryGetProperty("enteredDistanceUnit", out var unit)
                || unit.GetString()?.Equals("mi", StringComparison.OrdinalIgnoreCase) == true
                || unit.GetString()?.StartsWith("mile", StringComparison.OrdinalIgnoreCase) == true))
        {
            return enteredDistance;
        }

        return null;
    }

    private static string? ExtractStructuredString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return property.GetString();
    }

    private static bool TryGetDecimal(JsonElement element, string propertyName, out decimal value)
    {
        value = 0m;
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return false;
        }

        return property.ValueKind switch
        {
            JsonValueKind.Number => property.TryGetDecimal(out value),
            JsonValueKind.String => decimal.TryParse(property.GetString()?.Replace(',', '.'), out value),
            _ => false
        };
    }

    private static bool TryGetInt(JsonElement element, string propertyName, out int value)
    {
        value = 0;
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return false;
        }

        return property.ValueKind switch
        {
            JsonValueKind.Number => property.TryGetInt32(out value),
            JsonValueKind.String => int.TryParse(property.GetString(), out value),
            _ => false
        };
    }

    private static DeleteEntryPayload? EnrichDeletePayload(DeleteEntryPayload payload, CanonicalProposal proposal)
    {
        payload.EntryType = NormalizeEntryType(FirstNonBlank(payload.EntryType, proposal.Target));
        return string.IsNullOrWhiteSpace(payload.EntryType) ? null : payload;
    }

    private static string NormalizeEntryType(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return string.Empty;
        }

        if (normalized.StartsWith("last ", StringComparison.Ordinal))
        {
            normalized = normalized[5..];
        }

        return normalized is "breakfast" or "lunch" or "dinner" or "snack" ? "meal" : normalized;
    }

    private static string? FirstNonBlank(params string?[] values)
    {
        return values.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
    }

    private static string? MergeText(params object?[] values)
    {
        var parts = new List<string>();
        foreach (var value in values)
        {
            if (value is string text && !string.IsNullOrWhiteSpace(text))
            {
                parts.Add(text.Trim());
            }
            else if (value is IEnumerable<string> strings)
            {
                parts.AddRange(strings.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()));
            }
        }

        return parts.Count == 0 ? null : string.Join("\n", parts.Distinct(StringComparer.OrdinalIgnoreCase));
    }
}
