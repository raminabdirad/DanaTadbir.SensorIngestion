using DT.SensorIngestion.Application.Processing;

namespace DT.SensorIngestion.Cli;

/// <summary>Writes processing events to the console. The level comes from the method, not from the message.</summary>
public sealed class ConsoleProcessLogger : IProcessLogger
{
    public void Information(string message) => Console.WriteLine($"INFO {message}");

    public void Warning(string message) => Console.WriteLine($"WARN {message}");
}
