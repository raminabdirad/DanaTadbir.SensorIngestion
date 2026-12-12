namespace DT.SensorIngestion.Application.Processing;

public interface IReadingSource
{
    IList<string> ReadLines();
}