namespace DT.SensorIngestion.Api.Processing;

public sealed class LoggerProcessLogger : IProcessLogger
{
    private int _sequence;

    public void Information(string message) => Write(message);

    public void Warning(string message) => Write(message);

    void Write(string message)
    {
        var n = Interlocked.Increment(ref _sequence);
        Console.WriteLine($"[SEQ-NO: {n:000}] {message}");
        Console.WriteLine();
    }
}
