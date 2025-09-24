namespace SignalBooster.Core.Interfaces;

public interface IFileNoteReader
{
    Task<string> ReadAsync(string? path, CancellationToken ct = default);
}