namespace SignalBooster.Core.Models;

public sealed class ExtractionConfig
{
    public string Mode { get; set; } = "rule";

    public Dictionary<string, string> DeviceKeywords { get; init; } =
        new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> UsageKeywords { get; init; } =
        new(StringComparer.OrdinalIgnoreCase);
}