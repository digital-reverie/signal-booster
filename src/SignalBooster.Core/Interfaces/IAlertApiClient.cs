using SignalBooster.Core.Models;

namespace SignalBooster.Core.Interfaces;

public interface IAlertApiClient
{
    Task<(bool success, int statusCode, string responseBody)> PostAsync(
        string endpoint, DmeExtract extract, CancellationToken ct = default);
}