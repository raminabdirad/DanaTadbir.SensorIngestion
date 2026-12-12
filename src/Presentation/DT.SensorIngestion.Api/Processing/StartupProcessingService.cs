using DT.SensorIngestion.Api.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DT.SensorIngestion.Api.Processing;

public sealed class StartupProcessingService : IHostedService
{
    private readonly ProcessRunCoordinator _coordinator;
    private readonly ProcessingConfigModel _processing;
    private readonly IConfiguration _configuration;
    private readonly ILogger<StartupProcessingService> _logger;

    public StartupProcessingService(
        ProcessRunCoordinator coordinator,
        ConfigModel config,
        IConfiguration configuration,
        ILogger<StartupProcessingService> logger)
    {
        _coordinator = coordinator;
        _processing = config.Processing;
        _configuration = configuration;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // Host setting wins over configRegistry.json so API tests can disable the startup run.
        var enabled = bool.TryParse(_configuration["Processing:RunOnStartup"], out var overridden)
            ? overridden
            : _processing.RunOnStartup;
        if (!enabled)
            return Task.CompletedTask;

        try
        {
            if (_coordinator.TryRun() is null)
                _logger.LogWarning("Startup processing skipped, another run is already going.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Startup processing failed. The API keeps running.");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
