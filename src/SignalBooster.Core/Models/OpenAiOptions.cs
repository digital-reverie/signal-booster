namespace SignalBooster.Core.Models;

public sealed class OpenAiOptions
{
    public string BaseUrl { get; init; } = "https://api.openai.com/v1";
    public string Model { get; init; } = "";
    public string? ApiKey { get; init; }
    public string? ApiVersion { get; init; }
    public double? Temperature { get; init; } = 0;
    public int TimeoutSeconds { get; init; } = 12;
}