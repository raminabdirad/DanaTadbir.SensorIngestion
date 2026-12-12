using Microsoft.Extensions.Logging;

namespace DT.SensorIngestion.Api.Processing;

/// <summary>Sends processing events to the host's ILogger. The level comes from the method, not from the message.</summary>
public sealed class LoggerProcessLogger : IProcessLogger
{
    private readonly ILogger<LoggerProcessLogger> _logger;

    public LoggerProcessLogger(ILogger<LoggerProcessLogger> logger)
    {
        _logger = logger;
    }

    // I pass the text as an argument, not as the template. A message can contain braces (a rejected JSON line does),
    // and the logger would read them as placeholders.
    public void Information(string message) => _logger.LogInformation("{Message}", message);

    public void Warning(string message) => _logger.LogWarning("{Message}", message);
}
