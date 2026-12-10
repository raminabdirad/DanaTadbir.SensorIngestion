namespace DT.SensorIngestion.Application.Processing;

/// <summary>Where the lines to process come from. A file is one implementation.</summary>
public interface IReadingSource
{
    IList<string> ReadLines();
}
