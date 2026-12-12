using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DT.SensorIngestion.Api.Processing;

/// <summary>Processes the readings and rules folders once while the API starts.</summary>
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
        // A host setting "Processing:RunOnStartup" wins over configRegistry.json. The tests use it to switch the run off,
        // because the test host starts the real app and would otherwise process the real folders into the test's database.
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
            // I log the problem and let the API start anyway. It can still serve what is stored, and POST /process
            // gives the caller the same error again, so nothing is hidden.
            _logger.LogError(ex, "Startup processing failed. The API keeps running.");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
