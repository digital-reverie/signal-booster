using SignalBooster.Core.Models;

namespace SignalBooster.Core.Interfaces;

public interface INoteParser
{
    public NoteInput Parse(string text);
}