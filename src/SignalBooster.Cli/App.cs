using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SignalBooster.Core.Interfaces;
using SignalBooster.Core.Models;

namespace SignalBooster.Cli;

public sealed class App(
    INoteParser parser,
    IFileNoteReader fileNoteReader,
    IDmeExtractor extractor,
    IAlertApiClient apiClient,
    IConfiguration config,
    IOptions<ExtractionConfig> extractionConfig,
    ILogger<App> log)
{
    public async Task RunAsync(CancellationToken ct = default)
    {
        // Config values (can be set via appsettings.json, env, or CLI)
        var filePath = config["Input:Path"]; // --Input:Path=/path.txt
        var endpoint = config["Endpoint"] // --Endpoint=https://...
                       ?? "https://alert-api.com/DrExtract";

        log.LogInformation("Starting SignalBooster. filePath={FilePath} endpoint={Endpoint}", filePath, endpoint);

        string fileNoteString;
        //load file and content
        try
        {
            fileNoteString = await fileNoteReader.ReadAsync(filePath, ct);
            log.LogDebug("Note length={Length}", fileNoteString.Length);
        }
        catch (ArgumentException ex)
        {
            log.LogError(ex, "Error reading file note, please check file path");
            return;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Unknown Error in SignalBooster. filePath={FilePath}", filePath);
            return;
        }

        DmeExtract? extract = null;
        //TODO think about creating a fallback to rule if llm encoutner errors
        if (extractionConfig.Value.Mode == "llm")
        {
            throw new NotImplementedException();
            //TODO more thorough testing required for improved prompt engineering. 
            //textDmeExtractor.Extract(fileNoteString);
        }
        else
        {
            //Parse content and create a loose schema
            NoteInput? note = null;
            try
            {
                note = parser.Parse(fileNoteString);
                log.LogDebug("Note object={note}", note);
            }
            catch (ArgumentException ex)
            {
                log.LogError(ex, "Error parsing file, please check file content");
                return;
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Unknown error when parsing file note");
                return;
            }

            //Extract structured DME data
            extract = extractor.Extract(note);
            log.LogInformation("Extracted device={Device} provider={Provider}", extract.Device,
                extract.OrderingProvider);
        }

        //Send payload to API
        var (success, status, body) = await apiClient.PostAsync(endpoint, extract, ct);

        if (success)
            log.LogInformation("POST succeeded. Status={Status}. Body={Body}", status, body);
        else
            log.LogError("POST failed. Status={Status}. Body={Body}", status, body);
    }
}