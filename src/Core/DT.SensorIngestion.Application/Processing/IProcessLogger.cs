namespace DT.SensorIngestion.Application.Processing;

/// <summary>
/// Where processing reports rejections, sustained episodes, and raised alerts.
/// The use case depends on this, not on the console.
/// </summary>
public interface IProcessLogger
{
    void Information(string message);

    void Warning(string message);
}
