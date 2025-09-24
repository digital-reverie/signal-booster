namespace SignalBooster.Core.Models;

public class NoteInput
{
    public string? PatientName { get; set; }
    public string? Dob { get; set; }
    public string? Diagnosis { get; set; }
    public string? Prescription { get; set; }
    public string? Recommendation { get; set; }
    public string? Ahi { get; set; }
    public string? Usage { get; set; }
    public string? OrderingPhysician { get; set; }

    // Raw text retained for tracing/debug
    public string Raw { get; set; } = "";
}