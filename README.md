# SignalBooster

Reads a physician note (plain text **or** JSON with a configurable field path), extracts DME info, and POSTs the payload to an endpoint.
Extraction can be done via **rule-based parsing** or an **LLM** (OpenAI).

---

## Stack

* .NET 9
* DI: `Microsoft.Extensions.DependencyInjection` (no HostBuilder)
* HTTP: `IHttpClientFactory`
* Logging: Serilog (console)
* Tests: xUnit

---

## Modes

* **Rule** (default): raw string → line parser → config-driven rules
* **Llm**: raw string → OpenAI Responses API with `response_format: "json_object"` → deserialize to POCO

Select with `Extraction:Mode = Rule | Llm`.

---

## Quick Start

```bash
dotnet build
dotnet test
dotnet run --project src/SignalBooster
```

---

## Common Scenarios

### Read JSON note from a field (e.g., `"data"`)

```bash
dotnet run --project src/SignalBooster -- \
  --Input:Path=./note.json \
  --Input:JsonFieldPath=data
```

### Rule mode (explicit)

```bash
dotnet run --project src/SignalBooster -- \
  --Extraction:Mode=Rule \
  --Input:Path=./physician_note.txt
```

### LLM mode (OpenAI)

> Requires an API key via `OPENAI_API_KEY` (or `OpenAI:ApiKey` in config).

```bash
# PowerShell
setx OPENAI_API_KEY "sk-..."
# bash/zsh
export OPENAI_API_KEY="sk-..."

dotnet run --project src/SignalBooster -- \
  --Extraction:Mode=Llm \
  --OpenAI:Model=gpt-5.0-mini \
  --Input:Path=./note.json \
  --Input:JsonFieldPath=data
```

### LLM mode (Azure OpenAI)

```bash
dotnet run --project src/SignalBooster -- \
  --Extraction:Mode=Llm \
  --OpenAI:BaseUrl="https://<resource>.openai.azure.com/openai/deployments/<deployment>" \
  --OpenAI:ApiVersion=2024-08-01-preview \
  --OpenAI:Model=<deployment> \
  --OpenAI:ApiKey=<your-azure-key> \
  --Input:Path=./note.txt
```

### Override endpoint

```bash
dotnet run --project src/SignalBooster -- \
  --Endpoint=https://example.invalid/DrExtract
```

### Tweak vocab on the fly (Rule mode)

```bash
dotnet run --project src/SignalBooster -- \
  --Extraction:Mode=Rule \
  --Extraction:DeviceKeywords:BiPAP=BiPAP \
  --Extraction:UsageKeywords:nocturnal=sleep \
  --Input:Path=./note.txt
```

### Use an alternate config file

```bash
dotnet run --project src/SignalBooster -- -c ./prod.json
```

---

## Configuration

All keys can be overridden by **env vars** or **CLI flags** (see below).

`src/SignalBooster/appsettings.json`:

```json
{
  "Input": {
    "Path": "physician_note.txt",
    "JsonFieldPath": "data"
  },
  "Endpoint": "https://alert-api.com/DrExtract",

  "Extraction": {
    "Mode": "Rule",                // "Rule" or "Llm"
    "DeviceKeywords": {            // (Rule mode) phrase -> canonical device
      "cpap": "CPAP",
      "portable oxygen": "Oxygen Tank",
      "oxygen": "Oxygen Tank",
      "wheelchair": "Wheelchair"
    },
    "UsageKeywords": {             // (Rule mode) phrase -> usage
      "sleep": "sleep",
      "nocturnal": "sleep",
      "activity": "exertion",
      "exertion": "exertion"
    }
  },

  "OpenAI": {                      // (LLM mode)
    "BaseUrl": "https://api.openai.com/v1",
    "Model": "",
    "ApiKey": "",
    "ApiVersion": "",
    "Temperature": 0.0,
    "TimeoutSeconds": 30
  },

  "Serilog": {
    "MinimumLevel": "Information",
    "WriteTo": [{ "Name": "Console" }]
  }
}
```

### Environment variables (prefix `SB_`)

```bash
SB_Input__Path=./note.json
SB_Input__JsonFieldPath=data
SB_Endpoint=https://example.invalid/DrExtract
SB_Extraction__Mode=Llm
SB_OpenAI__Model=gpt-5.0-mini
# Prefer OPENAI_API_KEY (no SB_ prefix) for the key:
OPENAI_API_KEY=sk-...
```

### CLI options (annotated)

* `-c, --config <path>` — **optional** extra JSON config file
* `--Input:Path <file>` — **optional** (recommended)
* `--Input:JsonFieldPath <path>` — **optional** (for JSON notes)
* `--Endpoint <url>` — **optional** (defaults to placeholder)
* `--Extraction:Mode <Rule|Llm>` — **optional** (default `Rule`)
* `--Extraction:DeviceKeywords:<phrase>=<Device>` — **optional, repeatable** (Rule mode)
* `--Extraction:UsageKeywords:<phrase>=<usage>` — **optional, repeatable** (Rule mode)
* `--OpenAI:*` — **required when `Mode=Llm`** (`Model` + key via `OPENAI_API_KEY`)

---

## Config precedence

`appsettings.json` < per-user `~/.config/SignalBooster/config.json` (or `%APPDATA%\SignalBooster\config.json`) < `--config <file>` < env (`SB_...`) < CLI flags.

---

## Troubleshooting

* **appsettings.json not found at runtime**
  Ensure it copies to output in your `.csproj`:

  ```xml
  <ItemGroup>
    <None Update="appsettings.json">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
      <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
    </None>
  </ItemGroup>
  ```

* **Duplicate console logs**
  Either configure the console sink **in code** **or** in `appsettings.json`, not both. Also call `ClearProviders()` before `AddSerilog(...)`.

---

## AI Usage

* Used OpenAI tools to assist with tests, code review, and design brainstorming.
* LLM extraction uses the OpenAI Responses API with `response_format: "json_object"`; results are deserialized into the `DmeExtract` POCO and normalized in code for safety.

---

## Assumptions / Limitations

* `https://alert-api.com/DrExtract` is a placeholder endpoint.
* Rule extraction is intentionally simple and transparent; consider LLM mode for richer clinical text.
* Device/usage detection in Rule mode is **config-driven** via `Extraction` settings.
