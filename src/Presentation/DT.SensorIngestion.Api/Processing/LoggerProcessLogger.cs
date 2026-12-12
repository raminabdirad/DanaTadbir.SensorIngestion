using Microsoft.Extensions.Logging;

namespace DT.SensorIngestion.Api.Processing;

public sealed class LoggerProcessLogger : IProcessLogger
{
    private readonly ILogger<LoggerProcessLogger> _logger;

    public LoggerProcessLogger(ILogger<LoggerProcessLogger> logger)
    {
        _logger = logger;
    }

    // Pass the text as an argument — rejected JSON lines can contain braces that look like placeholders.
    public void Information(string message) => _logger.LogInformation("{Message}", message);

    public void Warning(string message) => _logger.LogWarning("{Message}", message);
}
