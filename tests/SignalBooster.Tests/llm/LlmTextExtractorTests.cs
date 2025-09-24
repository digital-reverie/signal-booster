using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SignalBooster.Core.Models;
using SignalBooster.Core.Services;

namespace SignalBooster.Tests.llm;

public class LlmTextDmeExtractorTests
{
    [Fact]
    public void Llm_ResponsesApi_Succeeds_And_Normalizes()
    {
        // The model's json_object (note Liters uses "LPM" to test normalization → "2 L")
        var dmeJson = @"{
            ""Device"": ""CPAP"",
            ""MaskType"": ""full face"",
            ""AddOns"": [""humidifier""],
            ""Qualifier"": ""AHI > 20"",
            ""OrderingProvider"": ""Dr. Foreman"",
            ""Liters"": ""2 LPM"",
            ""Usage"": ""sleep""
        }";

        // Responses API envelope: output[0].content[0].text = "<json>"
        var responsesPayload = $@"{{
            ""output"": [
              {{
                ""content"": [
                  {{ ""type"": ""output_text"", ""text"": {JsonSerializer.Serialize(dmeJson)} }}
                ]
              }}
            ]
        }}";

        var client = new HttpClient(new FakeHandler(responsesPayload))
        {
            BaseAddress = new Uri("https://api.openai.com/")
        };
        var httpFactory = new FakeFactory(client);

        var opt = Options.Create(new OpenAiOptions
        {
            BaseUrl = "https://api.openai.com/v1",
            Model = "gpt-5.0-mini",
            ApiKey = "sk-test"
        });

        var extractor = new LlmTextDmeExtractor(httpFactory, opt, new NullLogger<LlmTextDmeExtractor>());

        var text =
            "Recommendation: CPAP therapy with full face mask and heated humidifier. AHI: 28. Ordering Physician: Dr. Foreman.";
        var ex = extractor.Extract(text);

        Assert.Equal("CPAP", ex.Device);
        Assert.Equal("full face", ex.MaskType);
        Assert.Contains("humidifier", ex.AddOns!);
        Assert.Equal("AHI > 20", ex.Qualifier);
        Assert.Equal("Dr. Foreman", ex.OrderingProvider);
        Assert.Equal("2 L", ex.Liters); // normalized from "2 LPM"
        Assert.Equal("sleep", ex.Usage);
    }

    [Fact]
    public void Llm_ChatCompletions_Succeeds()
    {
        // Chat/completions envelope: choices[0].message.content = "<json>"
        var dmeJson = @"{
            ""Device"": ""Oxygen Tank"",
            ""MaskType"": null,
            ""AddOns"": null,
            ""Qualifier"": null,
            ""OrderingProvider"": ""Dr. Cuddy"",
            ""Liters"": ""3.5 L/min"",
            ""Usage"": ""sleep and exertion""
        }";

        var chatPayload = $@"{{
          ""choices"": [
            {{
              ""message"": {{
                ""content"": {JsonSerializer.Serialize(dmeJson)}
              }}
            }}
          ]
        }}";

        var client = new HttpClient(new FakeHandler(chatPayload))
        {
            BaseAddress = new Uri("https://api.openai.com/")
        };
        var httpFactory = new FakeFactory(client);

        var opt = Options.Create(new OpenAiOptions
        {
            BaseUrl = "https://api.openai.com/v1",
            Model = "gpt-5.0-mini",
            ApiKey = "sk-test"
        });

        var extractor = new LlmTextDmeExtractor(httpFactory, opt, new NullLogger<LlmTextDmeExtractor>());

        var ex = extractor.Extract(
            "Prescription: Requires portable oxygen tank delivering 3.5 L per minute during sleep and exertion. Ordered by Dr. Cuddy.");

        Assert.Equal("Oxygen Tank", ex.Device);
        Assert.Equal("Dr. Cuddy", ex.OrderingProvider);
        Assert.Equal("3.5 L", ex.Liters); // normalized from "3.5 L/min"
        Assert.Equal("sleep and exertion", ex.Usage);
    }

    [Fact]
    public void Llm_Throws_On_Http_Error()
    {
        var client = new HttpClient(new FakeHandler("{}", HttpStatusCode.BadRequest))
        {
            BaseAddress = new Uri("https://api.openai.com/")
        };
        var httpFactory = new FakeFactory(client);

        var opt = Options.Create(new OpenAiOptions
        {
            BaseUrl = "https://api.openai.com/v1",
            Model = "gpt-5.0-mini",
            ApiKey = "sk-test"
        });

        var extractor = new LlmTextDmeExtractor(httpFactory, opt, new NullLogger<LlmTextDmeExtractor>());

        Assert.ThrowsAny<Exception>(() => extractor.Extract("anything"));
    }

    [Fact]
    public void Llm_Throws_When_Model_Missing()
    {
        var client = new HttpClient(new FakeHandler("{}"))
        {
            BaseAddress = new Uri("https://api.openai.com/")
        };
        var httpFactory = new FakeFactory(client);

        var opt = Options.Create(new OpenAiOptions
        {
            BaseUrl = "https://api.openai.com/v1",
            Model = "", // <-- missing
            ApiKey = "sk-test"
        });

        var extractor = new LlmTextDmeExtractor(httpFactory, opt, new NullLogger<LlmTextDmeExtractor>());

        Assert.ThrowsAny<Exception>(() => extractor.Extract("anything"));
    }

    private sealed class FakeHandler(string body, HttpStatusCode code = HttpStatusCode.OK) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(code)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class FakeFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name = "")
        {
            return client;
        }
    }
}