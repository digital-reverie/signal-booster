using System.Text;
using Microsoft.Extensions.Logging;
using SignalBooster.Core.Interfaces;
using SignalBooster.Core.Models;

namespace SignalBooster.Core.Services;

public class NoteParser(ILogger<NoteParser> logger) : INoteParser
{
    public NoteInput Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Unable to parse: text cannot be null or whitespace.");

        var fields = new NoteInput { Raw = text };

        //normalize returns or new lines to new lines then split on new lines
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

        var map = new Dictionary<string, Action<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["patientname"] = v => fields.PatientName = v,
            ["dob"] = v => fields.Dob = v,
            ["diagnosis"] = v => fields.Diagnosis = v,
            ["prescription"] = v => fields.Prescription = v,
            ["recommendation"] = v => fields.Recommendation = v,
            ["ahi"] = v => fields.Ahi = v,
            ["usage"] = v => fields.Usage = v,
            ["orderingphysician"] = v => fields.OrderingPhysician = v,
            ["orderingprovider"] = v => fields.OrderingPhysician = v
        };

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;

            // split on first ':' or '='
            var idx = line.IndexOf(':');
            if (idx < 0) idx = line.IndexOf('=');
            //keep calm and continue on
            if (idx <= 0) continue;

            var key = NormalizeKey(line[..idx]);
            var val = line[(idx + 1)..].Trim();

            if (map.TryGetValue(key, out var set))
                set(val);
        }

        return fields;
    }

    private static string NormalizeKey(string key)
    {
        var sb = new StringBuilder(key.Length);
        foreach (var ch in key.Where(char.IsLetterOrDigit)) sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }
}