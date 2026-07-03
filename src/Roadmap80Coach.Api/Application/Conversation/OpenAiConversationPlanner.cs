using System.Net.Http.Headers;
using System.Text.Json.Serialization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Roadmap80Coach.Api.Application.Reasoning;
namespace Roadmap80Coach.Api.Application.Conversation;

public sealed class OpenAiConversationPlanner : IAiConversationPlanner
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const string AiUnavailableMessage = "AI interpretation is unavailable, so I saved your message as evidence but did not create a proposal.";
    private readonly HttpClient _httpClient;
    private readonly AiPlanningOptions _options;
    private readonly ICapabilityRegistry _capabilityRegistry;
    private readonly ICanonicalProposalMapper _canonicalProposalMapper;
    private readonly IReasoningObservability? _reasoningObservability;

    public OpenAiConversationPlanner(
        HttpClient httpClient,
        IOptions<AiPlanningOptions> options,
        ICapabilityRegistry capabilityRegistry,
        ICanonicalProposalMapper canonicalProposalMapper,
        IReasoningObservability? reasoningObservability = null)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _capabilityRegistry = capabilityRegistry;
        _canonicalProposalMapper = canonicalProposalMapper;
        _reasoningObservability = reasoningObservability;
    }

    public async Task<ConversationPlan> PlanAsync(string message, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var apiKey = Environment.GetEnvironmentVariable(_options.ApiKeyEnvironmentVariable);
        if (!_options.Enabled || string.IsNullOrWhiteSpace(apiKey))
        {
            return AiUnavailable("AI planning is disabled or not configured.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = new StringContent(
            JsonSerializer.Serialize(BuildRequest(message, nowUtc), JsonOptions),
            Encoding.UTF8,
            "application/json");

        var aiStarted = DateTimeOffset.UtcNow;
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var aiLatencyMs = (long)(DateTimeOffset.UtcNow - aiStarted).TotalMilliseconds;
        if (!response.IsSuccessStatusCode)
        {
            _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
                "AI Extraction",
                "openai.responses",
                "Canonical planning request.",
                $"HTTP {(int)response.StatusCode}.",
                "failed",
                aiLatencyMs,
                AiModel: _options.Model,
                LatencyMs: aiLatencyMs,
                Error: "AI planning request failed."));
            return AiUnavailable("AI planning request failed.", aiAvailable: true, aiRequestSent: true, aiResponseReceived: false);
        }

        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var tokenUsage = ExtractTokenUsage(document.RootElement);
        var outputText = ExtractOutputText(document.RootElement);
        if (string.IsNullOrWhiteSpace(outputText))
        {
            _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
                "AI Extraction",
                "openai.responses",
                "Canonical planning request.",
                "No structured output.",
                "failed",
                aiLatencyMs,
                AiModel: _options.Model,
                InputTokens: tokenUsage.InputTokens,
                OutputTokens: tokenUsage.OutputTokens,
                TotalTokens: tokenUsage.TotalTokens,
                LatencyMs: aiLatencyMs,
                Error: "AI planning returned no structured output."));
            return AiUnavailable("AI planning returned no structured output.", aiAvailable: true, aiRequestSent: true, aiResponseReceived: true);
        }

        AiExtractionResponse? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<AiExtractionResponse>(outputText, JsonOptions);
        }
        catch (JsonException)
        {
            _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
                "AI Extraction",
                "openai.responses",
                "Canonical planning request.",
                "Invalid JSON.",
                "failed",
                aiLatencyMs,
                AiModel: _options.Model,
                InputTokens: tokenUsage.InputTokens,
                OutputTokens: tokenUsage.OutputTokens,
                TotalTokens: tokenUsage.TotalTokens,
                LatencyMs: aiLatencyMs,
                Error: "AI planning returned invalid JSON."));
            return AiUnavailable("AI planning returned invalid JSON.", aiAvailable: true, aiRequestSent: true, aiResponseReceived: true);
        }

        var plan = BuildPlan(parsed);
        _reasoningObservability?.RecordEvent(new ReasoningTraceEventInput(
            "AI Extraction",
            "openai.responses",
            "Canonical planning request.",
            $"{plan.ResponseType}; commands={plan.PlannedCommands.Count}.",
            plan.PlannedCommands.Count > 0 ? "succeeded" : plan.ResponseType.ToString().ToLowerInvariant(),
            aiLatencyMs,
            AiModel: _options.Model,
            InputTokens: tokenUsage.InputTokens,
            OutputTokens: tokenUsage.OutputTokens,
            TotalTokens: tokenUsage.TotalTokens,
            LatencyMs: aiLatencyMs,
            Confidence: plan.Confidence,
            Error: plan.Diagnostics?.FailureReason));
        return plan;
    }

    private ConversationPlan BuildPlan(AiExtractionResponse? parsed)
    {
        var diagnostics = new AiPlanningDiagnostics(
            AiAvailable: true,
            AiRequestSent: true,
            AiResponseReceived: true,
            FallbackUsed: false,
            FailureReason: null);

        if (parsed is null)
        {
            return Unsupported("AI planning returned an empty response.", diagnostics with { FailureReason = "AI planning returned an empty response." });
        }

        if (parsed.ResponseType == "clarify")
        {
            return new ConversationPlan(
                ConversationResponseType.Clarify,
                Array.Empty<PlannedCommand>(),
                parsed.ClarificationQuestions?.Where(x => !string.IsNullOrWhiteSpace(x)).ToArray() ?? Array.Empty<string>(),
                parsed.Confidence,
                "AI requested clarification.",
                diagnostics);
        }

        var proposal = parsed.Proposals?.FirstOrDefault() ?? parsed.Proposal ?? parsed.AsTopLevelProposal();
        var normalizedCapability = NormalizeCapability(proposal?.Capability);
        if (proposal is null || normalizedCapability is null || _capabilityRegistry.Find(normalizedCapability) is null)
        {
            var failureReason = proposal is null
                ? $"AI planning did not return a proposal. responseType={parsed.ResponseType}; properties={parsed.PropertyNamesForDiagnostics()}."
                : $"AI planning returned unsupported capability '{proposal.Capability}'.";
            return Unsupported("AI planning did not return a supported capability.", diagnostics with { FailureReason = failureReason });
        }

        if (proposal.Confidence < _options.MinimumConfidenceThreshold && !IsRunUpdateProposal(proposal, normalizedCapability))
        {
            return new ConversationPlan(
                ConversationResponseType.Clarify,
                Array.Empty<PlannedCommand>(),
                new[] { "Can you add one more detail so I can log this correctly?" },
                proposal.Confidence,
                "AI confidence was below threshold.",
                diagnostics);
        }

        var canonicalProposal = new CanonicalProposal(
            normalizedCapability,
            proposal.Target,
            proposal.StructuredFields,
            proposal.Narrative,
            proposal.UnmappedInformation?.Where(x => !string.IsNullOrWhiteSpace(x)).ToArray() ?? Array.Empty<string>(),
            proposal.ClarificationQuestions?.Where(x => !string.IsNullOrWhiteSpace(x)).ToArray() ?? Array.Empty<string>(),
            proposal.Confidence,
            "ai_assisted");
        var plannedCommand = _canonicalProposalMapper.TryMap(canonicalProposal);
        if (plannedCommand is null)
        {
            return Unsupported(
                "AI planning could not map the canonical proposal to a command payload.",
                diagnostics with
                {
                    FailureReason = $"AI planning could not map capability '{canonicalProposal.Capability}' with structured fields '{StructuredFieldNamesForDiagnostics(canonicalProposal.StructuredFields)}'."
                });
        }

        return new ConversationPlan(
            ConversationResponseType.ProposeCommands,
            new[] { plannedCommand },
            Array.Empty<string>(),
            proposal.Confidence,
            "AI planned one canonical proposal.",
            diagnostics);
    }

    private static bool IsRunUpdateProposal(AiCanonicalProposal proposal, string normalizedCapability)
    {
        return string.Equals(normalizedCapability, CapabilityIds.UpdateRun, StringComparison.Ordinal)
            || (string.Equals(normalizedCapability, CapabilityIds.UpdateEntry, StringComparison.Ordinal)
                && string.Equals(proposal.Target, "run", StringComparison.OrdinalIgnoreCase))
            || (string.Equals(normalizedCapability, CapabilityIds.UpdateEntry, StringComparison.Ordinal)
                && string.Equals(proposal.Target, "last run", StringComparison.OrdinalIgnoreCase));
    }

    private static string? NormalizeCapability(string? capability)
    {
        return capability?.Trim() switch
        {
            CapabilityIds.LogWeight => CapabilityIds.LogWeight,
            "log_weight" => CapabilityIds.LogWeight,
            CapabilityIds.LogRun => CapabilityIds.LogRun,
            "log_run" => CapabilityIds.LogRun,
            CapabilityIds.CreateRun => CapabilityIds.CreateRun,
            CapabilityIds.LogMeal => CapabilityIds.LogMeal,
            "log_meal" => CapabilityIds.LogMeal,
            CapabilityIds.LogCapture => CapabilityIds.LogCapture,
            "log_capture" => CapabilityIds.LogCapture,
            CapabilityIds.LogFriction => CapabilityIds.LogFriction,
            "log_friction" => CapabilityIds.LogFriction,
            CapabilityIds.UpdateEntry => CapabilityIds.UpdateEntry,
            "update_entry" => CapabilityIds.UpdateEntry,
            CapabilityIds.UpdateRun => CapabilityIds.UpdateRun,
            CapabilityIds.DeleteEntry => CapabilityIds.DeleteEntry,
            "delete_entry" => CapabilityIds.DeleteEntry,
            _ => null
        };
    }

    private object BuildRequest(string message, DateTimeOffset nowUtc)
    {
        return new
        {
            model = _options.Model,
            input = new[]
            {
                new
                {
                    role = "system",
                    content = SystemPrompt(nowUtc)
                },
                new
                {
                    role = "user",
                    content = message
                }
            },
            text = new
            {
                format = new
                {
                    type = "json_schema",
                    name = "roadmap80_planning_response",
                    strict = false,
                    schema = ResponseSchema()
                }
            }
        };
    }

    private string SystemPrompt(DateTimeOffset nowUtc)
    {
        var capabilities = string.Join(
            "\n",
            _capabilityRegistry.All.Select(x => $"- {x.Capability}: {x.Description} Targets: {string.Join(", ", x.Targets)}"));
        return $"""
You create Roadmap80 proposals only. You never commit data.

Return a canonical proposal:
- capability
- target
- structuredFields
- narrative
- unmappedInformation
- clarificationQuestions
- confidence

Use existing payload field names in structuredFields.
Preserve all meaningful information. If it does not fit a structured field, put it in narrative or unmappedInformation.

For run updates:
- Use capability: run.update
- Use target: last run when user says “update last run” or “add notes to last run”
- Set structuredFields.entryType = "run"
- Leave structuredFields.entryId null unless C# provided it
- Extract total distance into distanceMi
- Extract avgHr, maxHr, rpe when present
- Put cleaned running details into narrative
- Do not copy the raw full sentence into notes/details
- Numbers followed by mph are speed, not distance
- For meal logs, use capability meal.log and target new meal. Extract mealType when stated or implied by breakfast/lunch/dinner/snack. Put the full food description, including smoke/test marker words, into structuredFields.description. Extract calories into structuredFields.caloriesKcal when stated as kcal or calories. Set structuredFields.mealAtUtc to the current timestamp when no meal time is stated. Set structuredFields.source = "chat", structuredFields.inferredFrom = "ai_assisted_text", and structuredFields.confidence to your proposal confidence.
- For weight logs, use capability weight.log and target new weight. Set structuredFields.enteredValue to the stated numeric weight, structuredFields.enteredUnit to kg or lb when stated, default unstated weight units to kg, structuredFields.weightKg to the kg value, and structuredFields.measuredAtUtc to the current timestamp when no time is stated.
- For run logs, use capability run.log and target new run. Extract enteredDistance and enteredDistanceUnit from the user's stated distance, calculate distanceM from structured distance and unit, extract enteredDuration and durationS when duration is stated, and set source/inferredFrom/confidence like other chat logs. Put extra meaningful running details into narrative or notes.
- Segment distances like “final 0.25 miles” belong in narrative, not distanceMi

Required example:
User:
Update last run - 4.0 miles speed 4.5 mph except final 0.25 miles at 5.4 mph. HR around 140, final part 154. RPE 4.

Expected:
responseType = propose
confidence = 0.95
capability = run.update
target = last run
structuredFields.entryType = run
structuredFields.entryId = null
structuredFields.distanceMi = 4.0
structuredFields.avgHr = 140
structuredFields.maxHr = 154
structuredFields.rpe = 4
narrative = Maintained 4.5 mph for most of the run, increasing to 5.4 mph during the final 0.25 miles.
unmappedInformation = []
notes/details = null or absent
Do not ask a clarification question for this message.
""";
    }

    private static object ResponseSchema()
    {
        return new
        {
            type = "object",
            additionalProperties = false,
            required = new[] { "responseType", "confidence", "proposals", "clarificationQuestions" },
            properties = new
            {
                responseType = new { type = "string", @enum = new[] { "propose", "clarify", "unsupported" } },
                confidence = new { type = "number", minimum = 0, maximum = 1 },
                proposals = new
                {
                    type = "array",
                    maxItems = 1,
                    items = new
                    {
                        type = "object",
                        additionalProperties = false,
                        required = new[] { "capability", "target", "structuredFields", "narrative", "unmappedInformation", "clarificationQuestions", "confidence" },
                        properties = new
                        {
                            capability = new { type = "string", @enum = new[] { CapabilityIds.UpdateRun, CapabilityIds.UpdateEntry, CapabilityIds.CreateRun, CapabilityIds.LogRun, CapabilityIds.LogMeal, CapabilityIds.LogWeight, CapabilityIds.LogCapture, CapabilityIds.LogFriction, CapabilityIds.DeleteEntry } },
                            target = new { type = new[] { "string", "null" } },
                            structuredFields = CapabilitySpecificStructuredFieldsSchema(),
                            narrative = new { type = new[] { "string", "null" } },
                            unmappedInformation = new { type = "array", items = new { type = "string" } },
                            clarificationQuestions = new { type = "array", items = new { type = "string" } },
                            confidence = new { type = "number", minimum = 0, maximum = 1 }
                        }
                    }
                },
                clarificationQuestions = new
                {
                    type = "array",
                    items = new { type = "string" }
                }
            }
        };
    }

    private static object CapabilitySpecificStructuredFieldsSchema()
    {
        return new
        {
            oneOf = new object[]
            {
                RunUpdateSchema(),
                RunCreateSchema(),
                MealLogSchema(),
                WeightLogSchema(),
                CaptureLogSchema(),
                FrictionLogSchema(),
                EntryDeleteSchema()
            }
        };
    }

    private static object RunUpdateSchema()
    {
        return new
        {
            type = "object",
            additionalProperties = false,
            description = "Use only for capability run.update or legacy entry.update when target is last run.",
            properties = new
            {
                entryType = new { type = new[] { "string", "null" }, @const = "run", description = "Always run." },
                entryId = new { type = new[] { "string", "null" }, description = "Leave null for last run. C# ContextResolver will populate it." },
                distanceMi = new { type = new[] { "number", "null" }, description = "Total run distance in miles. For '4.0 miles speed 4.5 mph...' use 4.0." },
                avgHr = new { type = new[] { "integer", "null" }, description = "Average heart rate. For 'HR around 140' use 140." },
                maxHr = new { type = new[] { "integer", "null" }, description = "Maximum/peak/final-part heart rate. For 'final part 154' use 154." },
                rpe = new { type = new[] { "integer", "null" }, description = "Rating of perceived exertion from 1 to 10. For 'RPE 4' use 4." },
                narrative = new { type = new[] { "string", "null" }, description = "Cleaned run narrative, such as the speed profile. Do not copy the raw full input." },
                notes = new { type = new[] { "string", "null" }, description = "Only leftover non-narrative note text. Do not copy the raw full input." },
                details = new { type = new[] { "string", "null" }, description = "Only leftover non-narrative detail text. Do not copy the raw full input." }
            }
        };
    }

    private static object RunCreateSchema()
    {
        return new
        {
            type = "object",
            additionalProperties = false,
            description = "Use for capability run.create.",
            properties = new
            {
                enteredDistance = new { type = new[] { "number", "null" } },
                enteredDistanceUnit = new { type = new[] { "string", "null" } },
                enteredDuration = new { type = new[] { "string", "null" } },
                startedAtUtc = new { type = new[] { "string", "null" } },
                avgHr = new { type = new[] { "integer", "null" } },
                maxHr = new { type = new[] { "integer", "null" } },
                rpe = new { type = new[] { "integer", "null" } },
                notes = new { type = new[] { "string", "null" } },
                distanceM = new { type = new[] { "integer", "null" } },
                durationS = new { type = new[] { "integer", "null" } },
                source = new { type = new[] { "string", "null" } },
                inferredFrom = new { type = new[] { "string", "null" } },
                confidence = new { type = new[] { "number", "null" }, minimum = 0, maximum = 1 }
            }
        };
    }

    private static object MealLogSchema()
    {
        return new
        {
            type = "object",
            additionalProperties = false,
            description = "Use for capability meal.log.",
            properties = new
            {
                mealType = new { type = new[] { "string", "null" } },
                description = new { type = new[] { "string", "null" } },
                caloriesKcal = new { type = new[] { "integer", "null" } },
                proteinG = new { type = new[] { "number", "null" } },
                carbsG = new { type = new[] { "number", "null" } },
                fatG = new { type = new[] { "number", "null" } },
                mealAtUtc = new { type = new[] { "string", "null" } },
                notes = new { type = new[] { "string", "null" } },
                source = new { type = new[] { "string", "null" } },
                inferredFrom = new { type = new[] { "string", "null" } },
                confidence = new { type = new[] { "number", "null" }, minimum = 0, maximum = 1 }
            }
        };
    }

    private static object WeightLogSchema()
    {
        return new
        {
            type = "object",
            additionalProperties = false,
            description = "Use for capability weight.log.",
            properties = new
            {
                enteredValue = new { type = new[] { "number", "null" } },
                enteredUnit = new { type = new[] { "string", "null" } },
                weightKg = new { type = new[] { "number", "null" } },
                measuredAtUtc = new { type = new[] { "string", "null" } }
            }
        };
    }

    private static object CaptureLogSchema()
    {
        return new
        {
            type = "object",
            additionalProperties = false,
            description = "Use for capability capture.log.",
            properties = new
            {
                entryType = new { type = new[] { "string", "null" } },
                title = new { type = new[] { "string", "null" } },
                details = new { type = new[] { "string", "null" } },
                amount = new { type = new[] { "number", "null" } },
                unit = new { type = new[] { "string", "null" } },
                occurredAtUtc = new { type = new[] { "string", "null" } }
            }
        };
    }

    private static object FrictionLogSchema()
    {
        return new
        {
            type = "object",
            additionalProperties = false,
            description = "Use for capability friction.log.",
            properties = new
            {
                type = new { type = new[] { "string", "null" } },
                title = new { type = new[] { "string", "null" } },
                description = new { type = new[] { "string", "null" } },
                area = new { type = new[] { "string", "null" } },
                severity = new { type = new[] { "string", "null" } }
            }
        };
    }

    private static object EntryDeleteSchema()
    {
        return new
        {
            type = "object",
            additionalProperties = false,
            description = "Use for capability entry.delete.",
            properties = new
            {
                entryType = new { type = new[] { "string", "null" } },
                entryId = new { type = new[] { "string", "null" } }
            }
        };
    }

    private static string? ExtractOutputText(JsonElement root)
    {
        if (root.TryGetProperty("output_text", out var outputText) && outputText.ValueKind == JsonValueKind.String)
        {
            return outputText.GetString();
        }

        if (!root.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var item in output.EnumerateArray())
        {
            if (!item.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var contentItem in content.EnumerateArray())
            {
                if (contentItem.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                {
                    return text.GetString();
                }
            }
        }

        return null;
    }

    private static TokenUsage ExtractTokenUsage(JsonElement root)
    {
        if (!root.TryGetProperty("usage", out var usage) || usage.ValueKind != JsonValueKind.Object)
        {
            return new TokenUsage(null, null, null);
        }

        return new TokenUsage(
            TryGetInt(usage, "input_tokens"),
            TryGetInt(usage, "output_tokens"),
            TryGetInt(usage, "total_tokens"));
    }

    private static int? TryGetInt(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.TryGetInt32(out var value)
            ? value
            : null;
    }

    private static string StructuredFieldNamesForDiagnostics(JsonElement structuredFields)
    {
        if (structuredFields.ValueKind != JsonValueKind.Object)
        {
            return structuredFields.ValueKind.ToString();
        }

        return string.Join(",", structuredFields.EnumerateObject().Select(x => x.Name));
    }

    private static ConversationPlan AiUnavailable(
        string failureReason,
        bool aiAvailable = false,
        bool aiRequestSent = false,
        bool aiResponseReceived = false)
    {
        return new ConversationPlan(
            ConversationResponseType.Clarify,
            Array.Empty<PlannedCommand>(),
            new[] { AiUnavailableMessage },
            0m,
            failureReason,
            new AiPlanningDiagnostics(
                AiAvailable: aiAvailable,
                AiRequestSent: aiRequestSent,
                AiResponseReceived: aiResponseReceived,
                FallbackUsed: false,
                FailureReason: failureReason));
    }

    private static ConversationPlan Unsupported(string explanation, AiPlanningDiagnostics? diagnostics = null)
    {
        return new ConversationPlan(
            ConversationResponseType.Unsupported,
            Array.Empty<PlannedCommand>(),
            Array.Empty<string>(),
            0m,
            explanation,
            diagnostics);
    }

    private sealed class AiExtractionResponse
    {
        public string ResponseType { get; set; } = "unsupported";
        public decimal Confidence { get; set; }
        public List<AiCanonicalProposal>? Proposals { get; set; }
        public AiCanonicalProposal? Proposal { get; set; }
        public List<string>? ClarificationQuestions { get; set; }
        public string? Capability { get; set; }
        public string? Target { get; set; }
        public JsonElement StructuredFields { get; set; }
        public string? Narrative { get; set; }
        public List<string>? UnmappedInformation { get; set; }
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtensionData { get; set; }

        public AiCanonicalProposal? AsTopLevelProposal()
        {
            if (string.IsNullOrWhiteSpace(Capability))
            {
                return null;
            }

            return new AiCanonicalProposal
            {
                Capability = Capability,
                Target = Target,
                StructuredFields = StructuredFields,
                Narrative = Narrative,
                UnmappedInformation = UnmappedInformation,
                ClarificationQuestions = ClarificationQuestions,
                Confidence = Confidence
            };
        }

        public string PropertyNamesForDiagnostics()
        {
            var names = new List<string>
            {
                nameof(ResponseType),
                nameof(Confidence)
            };

            if (Proposals is not null)
            {
                names.Add(nameof(Proposals));
            }

            if (Proposal is not null)
            {
                names.Add(nameof(Proposal));
            }

            if (ClarificationQuestions is not null)
            {
                names.Add(nameof(ClarificationQuestions));
            }

            if (!string.IsNullOrWhiteSpace(Capability))
            {
                names.Add(nameof(Capability));
            }

            if (ExtensionData is not null)
            {
                names.AddRange(ExtensionData.Keys);
            }

            return string.Join(",", names.Distinct(StringComparer.OrdinalIgnoreCase));
        }
    }

    private sealed class AiCanonicalProposal
    {
        public string Capability { get; set; } = string.Empty;
        public string? Target { get; set; }
        public JsonElement StructuredFields { get; set; }
        public string? Narrative { get; set; }
        public List<string>? UnmappedInformation { get; set; }
        public List<string>? ClarificationQuestions { get; set; }
        public decimal Confidence { get; set; }
    }

    private sealed record TokenUsage(int? InputTokens, int? OutputTokens, int? TotalTokens);
}
