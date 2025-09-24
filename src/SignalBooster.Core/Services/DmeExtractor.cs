using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SignalBooster.Core.Interfaces;
using SignalBooster.Core.Models;

namespace SignalBooster.Core.Services;

public sealed class DmeExtractor(IOptions<ExtractionConfig> cfg, ILogger<DmeExtractor> log) : IDmeExtractor
{
    // Oxygen flow like: 2, 2.5 with L/min / LPM / liters per minute / bare "L"
    private static readonly Regex LitersRx =
        new(@"(?<!\w)(\d+(?:\.\d+)?)\s*(?:lpm|l\/min|l\s*per\s*min(?:ute)?|liters?\s*per\s*min(?:ute)?|l)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public DmeExtract Extract(NoteInput f)
    {
        var pref = JoinNonEmpty(" ", f.Prescription, f.Recommendation);
        var other = JoinNonEmpty(" ", f.Diagnosis, f.Usage, f.Raw);
        var all = JoinNonEmpty(" ", pref, other);

        log.LogDebug("pref={pref},other={other},all={all}", pref, other, all);
        var device = DetermineDevice(pref) ?? DetermineDevice(all) ?? "Unknown";
        var liters = ExtractLiters(pref) ?? ExtractLiters(all);

        log.LogDebug("device={device}, liters={liters}", device, liters);
        var mask = device == "CPAP" && Contains(all, "full face") ? "full face" : null;

        log.LogDebug("mask={mask}", mask);

        var addOns = new List<string>();
        if (Contains(all, "humidifier")) addOns.Add("humidifier");

        string? qualifier = null;
        if (double.TryParse(f.Ahi, out var ahi) && ahi >= 20) qualifier = "AHI > 20";
        else if (Contains(all, "AHI > 20")) qualifier = "AHI > 20";

        var usage = string.IsNullOrWhiteSpace(f.Usage) ? InferUsage(all) : f.Usage;

        var provider = !string.IsNullOrWhiteSpace(f.OrderingPhysician) ? f.OrderingPhysician!.Trim() : "Unknown";
        if (!provider.StartsWith("Dr.", StringComparison.OrdinalIgnoreCase) && provider != "Unknown")
            provider = "Dr. " + provider;

        log.LogDebug("provider={provider}, usage={usage}", provider, usage);
        return new DmeExtract
        {
            Device = device,
            MaskType = mask,
            AddOns = addOns.Count == 0 ? null : addOns,
            Qualifier = qualifier,
            OrderingProvider = provider,
            Liters = liters,
            Usage = usage
        };
    }

    private string? DetermineDevice(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || cfg.Value.DeviceKeywords.Count == 0) return null;

        // longest phrase wins to avoid "oxygen" beating "portable oxygen"
        foreach (var kvp in cfg.Value.DeviceKeywords.OrderByDescending(k => k.Key.Length))
            if (text.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                return kvp.Value;
        return null;
    }

    private string? InferUsage(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || cfg.Value.UsageKeywords.Count == 0) return null;

        var hits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var kvp in cfg.Value.UsageKeywords.OrderByDescending(k => k.Key.Length))
            if (text.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                hits.Add(kvp.Value);

        if (hits.Count == 0) return null;

        var hasSleep = hits.Contains("sleep");
        var hasExert = hits.Contains("exertion");
        if (hasSleep && hasExert) return "sleep and exertion";
        if (hasSleep) return "sleep";
        if (hasExert) return "exertion";

        return hits.OrderBy(s => s).FirstOrDefault();
    }

    private static string? ExtractLiters(string s)
    {
        var m = LitersRx.Match(s);
        return m.Success ? m.Groups[1].Value + " L" : null;
    }

    private static bool Contains(string s, string needle)
    {
        return !string.IsNullOrEmpty(s) && s.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string JoinNonEmpty(string sep, params string?[] parts)
    {
        return string.Join(sep, parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }
}