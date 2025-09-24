using SignalBooster.Core.Models;

namespace SignalBooster.Core.Interfaces;

public interface IDmeExtractor
{
    DmeExtract Extract(NoteInput f);
}