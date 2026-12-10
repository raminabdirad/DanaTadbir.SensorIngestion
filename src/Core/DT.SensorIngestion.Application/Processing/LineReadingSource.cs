namespace DT.SensorIngestion.Application.Processing;

/// <summary>A reading source backed by lines already in memory. Used by tests and callers that parsed the input themselves.</summary>
public sealed class LineReadingSource : IReadingSource
{
    private readonly IList<string> _lines;

    public LineReadingSource(IList<string> lines)
    {
        _lines = lines;
    }

    public IList<string> ReadLines() => _lines;
}
