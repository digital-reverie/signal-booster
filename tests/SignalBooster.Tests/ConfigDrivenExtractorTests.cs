using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SignalBooster.Core.Models;
using SignalBooster.Core.Services;

namespace SignalBooster.Tests;

public class ConfigDrivenExtractorTests
{
    [Fact]
    public void Device_And_Usage_Comes_From_Config_Maps()
    {
        var cfg = Options.Create(new ExtractionConfig
        {
            DeviceKeywords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["portable oxygen"] = "Oxygen Tank",
                ["oxygen"] = "Oxygen Tank",
                ["cpap"] = "CPAP"
            },
            UsageKeywords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["nocturnal"] = "sleep",
                ["activity"] = "exertion"
            }
        });

        var extractor = new DmeExtractor(cfg, new NullLogger<DmeExtractor>());

        var f = new NoteInput
        {
            Prescription = "Requires a portable oxygen tank delivering 2 L per minute.",
            Recommendation = "Use nocturnal oxygen during activity.",
            OrderingPhysician = "Dr. Cuddy"
        };

        var ex = extractor.Extract(f);

        Assert.Equal("Oxygen Tank", ex.Device);
        Assert.Equal("2 L", ex.Liters);
        Assert.Equal("sleep and exertion", ex.Usage);
    }

    [Fact]
    public void Precedence_Prescription_Over_Recommendation_For_Measurement()
    {
        var cfg = Options.Create(new ExtractionConfig
        {
            DeviceKeywords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                { ["oxygen"] = "Oxygen Tank" },
            UsageKeywords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["sleep"] = "sleep" }
        });

        var extractor = new DmeExtractor(cfg, new NullLogger<DmeExtractor>());

        var f = new NoteInput
        {
            Prescription = "Portable oxygen delivering 3.5 l/min.",
            Recommendation = "Consider oxygen 1 LPM as needed."
        };

        var ex = extractor.Extract(f);
        Assert.Equal("Oxygen Tank", ex.Device);
        Assert.Equal("3.5 L", ex.Liters);
    }
}