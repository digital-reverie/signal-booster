using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SignalBooster.Core.Services;

namespace SignalBooster.Tests;

public class ReaderJsonPathTests
{
    [Fact]
    public async Task Reader_JsonFieldPath_Extracts_Data_String()
    {
        var json = """
                   {
                     "data": "Patient Name: Lisa Turner\nAHI: 28\nRecommendation: CPAP therapy with full face mask and heated humidifier.\nOrdering Physician: Dr. Foreman\n"
                   }
                   """;

        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Input:JsonFieldPath"] = "data"
            })
            .Build();

        var reader = new FileFileNoteReader(new NullLogger<FileFileNoteReader>(), cfg);

        var tmp = Path.GetTempFileName();
        await File.WriteAllTextAsync(tmp, json);
        try
        {
            var text = await reader.ReadAsync(tmp);
            Assert.Contains("Lisa Turner", text);
            Assert.Contains("AHI: 28", text);
        }
        finally
        {
            File.Delete(tmp);
        }
    }
}