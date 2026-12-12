namespace DT.SensorIngestion.Application.Processing;

public sealed class LineReadingSource : IReadingSource
{
    private readonly IList<string> _lines;

    public LineReadingSource(IList<string> lines)
    {
        _lines = lines;
    }

    public IList<string> ReadLines() => _lines;
}