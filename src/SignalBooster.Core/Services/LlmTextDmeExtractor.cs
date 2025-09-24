using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SignalBooster.Core.Interfaces;
using SignalBooster.Core.Interfaces;
using SignalBooster.Core.Models;

namespace SignalBooster.Core.Services;

public sealed class LlmTextDmeExtractor(
    IHttpClientFactory http,
    IOptions<OpenAiOptions> opt,
    ILogger<LlmTextDmeExtractor> log)
    : ILlmTextDmeExtractor
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly OpenAiOptions _opt = opt.Value;

    public DmeExtract Extract(string noteText)
    {
        try
        {
            var json = CallOpenAiAsync(noteText ?? string.Empty).GetAwaiter().GetResult();

            var obj = JsonSerializer.Deserialize<DmeExtract>(json, JsonOpts)
                      ?? throw new InvalidOperationException("Empty LLM JSON.");

            return obj;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "LLM extraction failed");
            throw;
        }
    }

    private async Task<string> CallOpenAiAsync(string noteText, CancellationToken ct = default)
    {
        var apiKey = _opt.ApiKey ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("OpenAI API key missing. Set OpenAI:ApiKey or OPENAI_API_KEY.");
        if (string.IsNullOrWhiteSpace(_opt.Model))
            throw new InvalidOperationException("OpenAI:Model is required for LLM extraction.");

        var client = http.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(Math.Max(5, _opt.TimeoutSeconds));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var endpoint = BuildResponsesEndpoint(_opt.BaseUrl, _opt.ApiVersion);
        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);

        var payload = new
        {
            model = _opt.Model,
            input = new object[]
            {
                new
                {
                    role = "system",
                    content = new object[]
                    {
                        new
                        {
                            type = "text", text =
                                @"@""You are a strict extractor for Durable Medical Equipment (DME).
Return ONLY a single JSON object with EXACTLY these C# property names and canonical values:

{
  """"Device"""": """"CPAP|Oxygen Tank|Wheelchair|Unknown"""",
  """"MaskType"""": string|null,                        // short phrase like """"full face"""" when applicable
  """"AddOns"""": string[]|null,                        // e.g., [""""humidifier""""]; null when none
  """"Qualifier"""": string|null,                       // """"AHI > 20"""" if stated or AHI >= 20; else null
  """"OrderingProvider"""": string,                     // """"Dr. <Name>"""" when a physician is present; else """"Unknown""""
  """"Liters"""": string|null,                          // extract numeric oxygen flow and RETURN AS: """"<number> L"""" (e.g., """"2 L"""", """"3.5 L"""")
  """"Usage"""": """"sleep|exertion|sleep and exertion|rest|null""""
}

Normalization rules you MUST follow:
- Device: map synonyms to the 4 allowed strings; if uncertain, use """"Unknown"""".
- Liters: accept forms like """"2 LPM"""", """"2 L/min"""", """"2 liters per minute"""", """"2 L"""". Always output """"<number> L"""".
- Usage: map synonyms (""""nocturnal"""" → """"sleep""""; """"activity/ambulation/exercise"""" → """"exertion"""").
  If both sleep and exertion are indicated, output """"sleep and exertion"""". Otherwise one of the allowed values or null.
- AddOns: include """"humidifier"""" if any humidifier/heated humidifier is present; otherwise null.
- OrderingProvider: if a physician name is present, prefix with """"Dr."""" if not already; otherwise """"Unknown"""".
- Do not include any extra properties or prose—return only the JSON object.""
"
                        }
                    }
                },
                new { role = "user", content = new object[] { new { type = "text", text = noteText } } }
            },
            temperature = _opt.Temperature ?? 0,
            response_format = new { type = "json_object" } // <-- no schema; we'll deserialize to POCO
        };

        req.Content = new StringContent(JsonSerializer.Serialize(payload, JsonOpts), Encoding.UTF8, "application/json");

        using var resp = await client.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"OpenAI error {(int)resp.StatusCode}: {body}");

        if (TryExtractResponsesText(body, out var json)) return json;
        if (TryExtractChatText(body, out json)) return json; // tolerate chat/completions base URL

        throw new InvalidOperationException("Could not locate structured JSON in response.");
    }

    private static string BuildResponsesEndpoint(string baseUrl, string? apiVersion)
    {
        var url = baseUrl.TrimEnd('/') + "/responses";
        if (!string.IsNullOrWhiteSpace(apiVersion))
            url += (url.Contains('?') ? "&" : "?") + "api-version=" + Uri.EscapeDataString(apiVersion);
        return url;
    }

    // Responses API: output[0].content[0].text
    private static bool TryExtractResponsesText(string body, out string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("output", out var output) &&
                output.ValueKind == JsonValueKind.Array && output.GetArrayLength() > 0)
            {
                var content = output[0].GetProperty("content");
                if (content.ValueKind == JsonValueKind.Array && content.GetArrayLength() > 0)
                {
                    var first = content[0];
                    if (first.TryGetProperty("text", out var t))
                    {
                        json = t.GetString() ?? "";
                        return !string.IsNullOrWhiteSpace(json);
                    }
                }
            }
        }
        catch
        {
        }

        json = "";
        return false;
    }

    // Chat completions fallback: choices[0].message.content
    private static bool TryExtractChatText(string body, out string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("choices", out var choices) &&
                choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() > 0)
            {
                var msg = choices[0].GetProperty("message");
                if (msg.TryGetProperty("content", out var content))
                {
                    json = content.GetString() ?? "";
                    return !string.IsNullOrWhiteSpace(json);
                }
            }
        }
        catch
        {
        }

        json = "";
        return false;
    }
}