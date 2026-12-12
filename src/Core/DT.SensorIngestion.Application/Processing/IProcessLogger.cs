namespace DT.SensorIngestion.Application.Processing;

public interface IProcessLogger
{
    void Information(string message);

    void Warning(string message);
}