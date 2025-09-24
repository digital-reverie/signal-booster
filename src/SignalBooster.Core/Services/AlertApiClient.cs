using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using SignalBooster.Core.Interfaces;
using SignalBooster.Core.Models;

namespace SignalBooster.Core.Services;

public sealed class AlertApiClient(IHttpClientFactory httpFactory, ILogger<AlertApiClient> log)
    : IAlertApiClient
{
    public async Task<(bool success, int statusCode, string responseBody)> PostAsync(
        string endpoint, DmeExtract extract, CancellationToken ct = default)
    {
        using var client = httpFactory.CreateClient();
        try
        {
            log.LogInformation("posting extract to {Endpoint}", endpoint);
            using var resp = await client.PostAsJsonAsync(endpoint, extract, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            log.LogDebug("response={resp}, body={body}", resp, body);
            return (resp.IsSuccessStatusCode, (int)resp.StatusCode, body);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Error posting to {Endpoint}", endpoint);
            return (false, 0, ex.Message);
        }
    }
}