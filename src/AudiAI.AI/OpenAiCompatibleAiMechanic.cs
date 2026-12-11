using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;

namespace AudiAI.AI;

/// <summary>
/// OpenAI-compatible client for rephrasing the rule engine's hypotheses.
/// Works with any OpenAI-compatible endpoint (OpenRouter, OpenAI, Groq, Ollama, LM Studio, etc.).
/// </summary>
public sealed class OpenAiCompatibleAiMechanic : IAiMechanicRefiner
{
    private readonly HttpClient _http;
    private readonly AiProviderSettings _settings;
    private readonly Func<string, string?> _environment;

    public OpenAiCompatibleAiMechanic(
        HttpClient http,
        AiProviderSettings settings,
        Func<string, string?>? environment = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _environment = environment ?? Environment.GetEnvironmentVariable;
    }

    public bool IsConfigured => _settings.IsConfigured;

    public async Task<AiMechanicResult?> RefineAsync(
        AiMechanicRequest request,
        AiMechanicResult baseline,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured || baseline.Hypotheses is null || baseline.Hypotheses.Count == 0)
        {
            return null;
        }

        var apiKey = _environment(_settings.ApiKeyEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(apiKey) && _settings.Provider != AiProviderKind.Local)
        {
            return null;
        }

        try
        {
            var prompt = BuildPrompt(request, baseline);
            var body = new
            {
                model = _settings.Model,
                messages = new[]
                {
                    new { role = "system", content = SystemPrompt },
                    new { role = "user", content = prompt }
                },
                temperature = 0.0,
                max_tokens = 1500
            };

            var jsonBody = JsonSerializer.Serialize(body);
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, _settings.Endpoint)
            {
                Content = new StringContent(jsonBody, Encoding.UTF8, "application/json")
            };

            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            }

            using var response = await _http.SendAsync(httpRequest, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var parsed = JsonDocument.Parse(json);

            if (!parsed.RootElement.TryGetProperty("choices", out var choices) ||
                choices.GetArrayLength() == 0)
            {
                return null;
            }

            var messageContent = choices[0].GetProperty("message").GetProperty("content").GetString();
            if (string.IsNullOrWhiteSpace(messageContent))
            {
                return null;
            }

            var cleaned = CleanJson(messageContent);
            var llmResponse = JsonSerializer.Deserialize<LlmResponse>(cleaned, JsonOptions);
            if (llmResponse is null || llmResponse.Hypotheses is null)
            {
                return null;
            }

            return MergeWithBaseline(request, baseline, llmResponse);
        }
        catch
        {
            return null;
        }
    }

    private static string SystemPrompt =>
        "Du är en fordonsekspert som formulerar om redan rankade hypoteser. " +
        "Du får ENBART returnera JSON med summary och hypotheses-array. " +
        "Lägg inte till, ta bort eller byt hypotes-id. Styrka, bevis och relaterade koder ändras aldrig.";

    private static string BuildPrompt(AiMechanicRequest request, AiMechanicResult baseline)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Fordon: {request.Vehicle.Manufacturer} {request.Vehicle.Model} {request.Vehicle.ModelYear} {request.Vehicle.EngineCode}");
        sb.AppendLine();

        sb.AppendLine("Felkoder:");
        foreach (var dtc in request.Dtcs)
        {
            sb.AppendLine($"  {dtc.Code} ({dtc.Status})");
        }

        sb.AppendLine();
        sb.AppendLine("Livedata:");
        foreach (var reading in request.LiveData)
        {
            sb.AppendLine($"  {reading.Key}: {reading.Value} {reading.Unit}");
        }

        sb.AppendLine();
        sb.AppendLine("Baslinje-hypoteser (endast dessa id:n är tillåtna):");
        foreach (var h in baseline.Hypotheses!)
        {
            sb.AppendLine($"  {h.Id} – {h.Title} (styrka: {h.StrengthLabel}) – {h.Reasoning}");
        }

        return sb.ToString();
    }

    private static string CleanJson(string input)
    {
        var trimmed = input.Trim();
        if (trimmed.StartsWith("```json"))
        {
            trimmed = trimmed[7..];
        }
        else if (trimmed.StartsWith("```"))
        {
            trimmed = trimmed[3..];
        }

        if (trimmed.EndsWith("```"))
        {
            trimmed = trimmed[..^3];
        }

        return trimmed.Trim();
    }

    private static AiMechanicResult? MergeWithBaseline(
        AiMechanicRequest request,
        AiMechanicResult baseline,
        LlmResponse llm)
    {
        var baselineMap = baseline.Hypotheses!.ToDictionary(h => h.Id, h => h);

        var merged = new List<AiHypothesis>();
        if (llm.Hypotheses is null)
        {
            return null;
        }

        foreach (var llmHyp in llm.Hypotheses)
        {
            if (!baselineMap.TryGetValue(llmHyp.Id, out var baseHyp))
            {
                // LLM returned unknown id - reject entire response
                return null;
            }

            merged.Add(baseHyp with
            {
                Reasoning = llmHyp.Reasoning ?? baseHyp.Reasoning,
                NextChecks = llmHyp.NextChecks ?? baseHyp.NextChecks
            });
        }

        // Ensure all baseline hypotheses are present (even if LLM didn't mention them)
        foreach (var baseHyp in baseline.Hypotheses!)
        {
            if (!merged.Any(h => h.Id == baseHyp.Id))
            {
                merged.Add(baseHyp);
            }
        }

        // Validate no invented DTC codes in summary or reasoning
        var allCodes = request.Dtcs.Select(d => d.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (ContainsUnknownCode(llm.Summary ?? "", allCodes) ||
            merged.Any(h => ContainsUnknownCode(h.Reasoning, allCodes)) ||
            merged.Any(h => h.NextChecks.Any(c => ContainsUnknownCode(c, allCodes))))
        {
            return null;
        }

        return baseline with
        {
            Summary = llm.Summary ?? baseline.Summary,
            Hypotheses = merged,
            Provider = "AI-formulering",
            Detail = baseline.Detail
        };
    }

    private static bool ContainsUnknownCode(string text, HashSet<string> allowedCodes)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        // Simple check for P-codes in text
        var words = text.Split([' ', ',', ';', ':', '.', '(', ')', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var word in words)
        {
            if (word.Length >= 5 && word[0] == 'P' && char.IsDigit(word[1]) && char.IsDigit(word[2]) && char.IsDigit(word[3]) && char.IsDigit(word[4]))
            {
                var code = word[..5].ToUpperInvariant();
                if (!allowedCodes.Contains(code))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private sealed record LlmResponse(
        string? Summary,
        IReadOnlyList<LlmHypothesis>? Hypotheses);

    private sealed record LlmHypothesis(
        string Id,
        string? Reasoning,
        IReadOnlyList<string>? NextChecks);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };
}
