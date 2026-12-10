using DT.SensorIngestion.Application.Processing;

namespace DT.SensorIngestion.Infrastructure.Readings;

public sealed class FileReadingSource : IReadingSource
{
    private readonly string _path;

    public FileReadingSource(string path)
    {
        _path = path;
    }

    public IList<string> ReadLines() => File.ReadAllLines(_path);
}
