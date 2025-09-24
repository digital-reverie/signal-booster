using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SignalBooster.Cli;
using SignalBooster.Core.Interfaces;
using SignalBooster.Core.Models;
using SignalBooster.Core.Services;

namespace SignalBooster.Tests.E2E;

public class E2EReadParseExtractPostTests
{
    [Fact]
    public async Task ReadsFile_ParsesAndExtracts_PostsExpectedPayload()
    {
        var json = """
                   {
                     "data": "Patient Name: Lisa Turner\nDOB: 09/23/1984\nDiagnosis: Severe sleep apnea\nRecommendation: CPAP therapy with full face mask and heated humidifier.\nAHI: 28\nOrdering Physician: Dr. Foreman\n"
                   }
                   """;

        var tmpPath = Path.GetTempFileName();
        await File.WriteAllTextAsync(tmpPath, json);

        try
        {
            // In-memory config for the app
            var endpoint = "https://test.invalid/DrExtract";
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Input:Path"] = tmpPath,
                    ["Input:JsonFieldPath"] = "data",
                    ["Endpoint"] = endpoint
                })
                .Build();

            var readerLogger = new NullLogger<FileFileNoteReader>();
            var appLogger = new NullLogger<App>();

            IFileNoteReader reader = new FileFileNoteReader(readerLogger, config);
            INoteParser parser = new NoteParser(new NullLogger<NoteParser>());

            var fakeApi = new FakeAlertApiClient();
            var extractionOptions = Options.Create(new ExtractionConfig
            {
                Mode = "rule",
                DeviceKeywords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["cpap"] = "CPAP",
                    ["oxygen"] = "Oxygen Tank"
                },
                UsageKeywords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["sleep"] = "sleep",
                    ["exertion"] = "exertion",
                    ["nocturnal"] = "sleep"
                }
            });
            IDmeExtractor extractor = new DmeExtractor(extractionOptions, new NullLogger<DmeExtractor>());
            
            var app = new App(parser, reader, extractor,fakeApi, config, extractionOptions, appLogger);

            await app.RunAsync();

            Assert.True(fakeApi.Called);
            Assert.Equal(endpoint, fakeApi.LastEndpoint);

            var ex = fakeApi.LastExtract!;
            Assert.Equal("CPAP", ex.Device);
            Assert.Equal("full face", ex.MaskType);
            Assert.Contains("humidifier", ex.AddOns!); // heated humidifier -> "humidifier"
            Assert.Equal("AHI > 20", ex.Qualifier); // AHI: 28 -> AHI > 20
            Assert.Equal("Dr. Foreman", ex.OrderingProvider);
            Assert.Null(ex.Liters); // not an oxygen note
            // Usage not explicitly set in the note text; extractor may leave it null
        }
        finally
        {
            // Cleanup
            if (File.Exists(tmpPath)) File.Delete(tmpPath);
        }
    }

    private sealed class FakeAlertApiClient : IAlertApiClient
    {
        public bool Called { get; private set; }
        public string? LastEndpoint { get; private set; }
        public DmeExtract? LastExtract { get; private set; }

        public Task<(bool success, int statusCode, string responseBody)> PostAsync(
            string endpoint, DmeExtract extract, CancellationToken ct = default)
        {
            Called = true;
            LastEndpoint = endpoint;
            LastExtract = extract;
            return Task.FromResult((true, 200, "OK"));
        }
    }
}