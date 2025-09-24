using Microsoft.Extensions.Logging.Abstractions;
using SignalBooster.Core.Services;

namespace SignalBooster.Tests.rules;

public class ParsingAndExtractionTests
{
    [Fact]
    public void LineParser_TextForm_ToFields()
    {
        var text = """
                   Patient Name: Harold Finch
                   DOB: 04/12/1952
                   Diagnosis: COPD
                   Prescription: Requires a portable oxygen tank delivering 2 L per minute.
                   Usage: During sleep and exertion.
                   Ordering Physician: Dr. Cuddy
                   """;

        var parser = new NoteParser(new NullLogger<NoteParser>());
        var f = parser.Parse(text);

        Assert.Equal("Harold Finch", f.PatientName);
        Assert.Equal("COPD", f.Diagnosis);
        Assert.Equal("During sleep and exertion.", f.Usage);
        Assert.Equal("Dr. Cuddy", f.OrderingPhysician);
    }
}