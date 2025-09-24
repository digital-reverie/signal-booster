using SignalBooster.Core.Models;

namespace SignalBooster.Core.Interfaces;

public interface ILlmTextDmeExtractor
{
    DmeExtract Extract(string noteText);
}