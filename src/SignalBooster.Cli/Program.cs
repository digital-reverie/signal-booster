using System.Collections.Frozen;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using SignalBooster.Core;
using SignalBooster.Core.Models;
using SignalBooster.Core.Services;
using SignalBooster.Core.Interfaces;
using SignalBooster.Cli.Helpers;
using SignalBooster.Cli;
using Serilog;


// config precedence: appsettings.json < user config < --config < env(SB_) < CLI ----
// allow "-c" as short for "--config"
var switchMap = new Dictionary<string, string> { ["-c"] = "config" }
    .ToFrozenDictionary();

// build full configuration
// bootstrap only to read --config
var bootstrap = new ConfigurationBuilder()
    .AddCommandLine(args, switchMap)
    .Build();

var explicitConfigPath = bootstrap["config"]; // e.g. --config=./prod.json
var userConfigPath = ConfigHelper.GetUserConfigPath("SignalBooster");

var configurationBuilder = new ConfigurationBuilder()
    // If you keep appsettings.json next to the EXE, keep AppContext.BaseDirectory
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);

// optional per-user config (~/.config/SignalBooster/config.json or %APPDATA%\SignalBooster\config.json)
if (!string.IsNullOrWhiteSpace(userConfigPath) && File.Exists(userConfigPath))
    configurationBuilder.AddJsonFile(userConfigPath, optional: true, reloadOnChange: true);

// optional explicit --config
if (!string.IsNullOrWhiteSpace(explicitConfigPath))
    configurationBuilder.AddJsonFile(explicitConfigPath, optional: false, reloadOnChange: true);

// env + CLI
configurationBuilder
    .AddEnvironmentVariables(prefix: "SB_")
    .AddCommandLine(args, switchMap);

var configuration = configurationBuilder.Build();


// Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(configuration)
    .Enrich.FromLogContext()
    .CreateLogger();

Log.Logger.Information("Starting SignalBooster…");

// DI container
var services = new ServiceCollection();

// logging provider
services.AddLogging(builder => builder.AddSerilog(Log.Logger));

// HTTP factory (for AlertApiClient)
services.AddHttpClient();

// bind options: Extraction section -> IOptions<ExtractionConfig>
services.Configure<ExtractionConfig>(configuration.GetSection("Extraction"));
services.Configure<OpenAiOptions>(configuration.GetSection("OpenAI"));

// services 
services.AddSingleton<IFileNoteReader, FileFileNoteReader>();
services.AddSingleton<INoteParser, NoteParser>();
services.AddSingleton<IDmeExtractor, DmeExtractor>();
services.AddSingleton<IAlertApiClient, AlertApiClient>();
services.AddSingleton<ILlmTextDmeExtractor, LlmTextDmeExtractor>();

// main app + IConfiguration
services.AddSingleton<IConfiguration>(configuration);
services.AddSingleton<App>();

// build provider
await using var provider = services.BuildServiceProvider();

// run
try
{
    var app = provider.GetRequiredService<App>();
    var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        cts.Cancel();
    };
    await app.RunAsync(cts.Token);
    Log.Logger.Information("SignalBooster finished.");
}
catch (Exception ex)
{
    Log.Logger.Fatal(ex, "Fatal error running SignalBooster");
}
finally
{
    Log.CloseAndFlush();
}