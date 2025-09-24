using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SignalBooster.Core.Interfaces;

namespace SignalBooster.Core.Services;

public sealed class FileFileNoteReader(ILogger<FileFileNoteReader> log, IConfiguration config) : IFileNoteReader
{
    public async Task<string> ReadAsync(string? path, CancellationToken ct = default)
    {
        string raw;
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            log.LogInformation("Reading input from file: {Path}", path);
            raw = await File.ReadAllTextAsync(path, ct);
        }
        else
        {
            log.LogWarning("File not provided or not found. Using default sample note.");
            throw new ArgumentException("File not provided or not found");
        }

        var jsonFieldPath = config["Input:JsonFieldPath"];
        if (!string.IsNullOrWhiteSpace(jsonFieldPath) && LooksLikeJson(raw))
        {
            if (TryExtractJsonStringField(raw, jsonFieldPath!, out var extracted))
                return extracted;

            log.LogWarning("JsonFieldPath '{Path}' not found or not a string; falling back to raw text.",
                jsonFieldPath);
        }

        return raw;
    }

    private static bool LooksLikeJson(string s)
    {
        return s.AsSpan().TrimStart().StartsWith("{", StringComparison.Ordinal) ||
               s.AsSpan().TrimStart().StartsWith("[", StringComparison.Ordinal);
    }

    // NEW: Simple, robust JSONPath extractor – no custom tokenizer.
    private static bool TryExtractJsonStringField(string json, string path, out string value)
    {
        try
        {
            // Accept "data" or full JSONPath like "$.payload.note"
            var normalized = path.StartsWith("$", StringComparison.Ordinal) ? path : "$." + path;
            var token = JToken.Parse(json).SelectToken(normalized);
            if (token is null)
            {
                value = "";
                return false;
            }

            value = token.Type == JTokenType.String
                ? token.Value<string>()!
                : token.ToString(Formatting.None);
            return true;
        }
        catch (Exception)
        {
            value = "";
            return false;
        }
    }
}