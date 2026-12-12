using System;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;

namespace DT.SensorIngestion.Api.Processing;

/// <summary>
/// The one place that starts a processing run. The startup run and POST /process both come here,
/// so a run can never overlap with another one.
/// </summary>
public sealed class ProcessRunCoordinator
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ProcessingConfigModel _processing;
    private readonly IProcessLogger _logger;

    // Two runs at the same time would both delete and rewrite the rule results and the alerts, and SQLite would
    // give "database is locked" errors. I use a gate with no waiting: if a run is going, the caller is told, and it
    // does not queue up. I think for a job like this that is better than a second run that starts right after the first.
    private readonly SemaphoreSlim _gate = new(1, 1);

    public ProcessRunCoordinator(IServiceScopeFactory scopes, ConfigModel config, IProcessLogger logger)
    {
        _scopes = scopes;
        _processing = config.Processing;
        _logger = logger;
    }

    /// <summary>Runs the processing once. Returns null when another run is already going.</summary>
    public ProcessReportModel? TryRun()
    {
        if (!_gate.Wait(0))
            return null;

        try
        {
            // These two folders are relative to the application root. ProcessingConfigModel explains what that means.
            // Nobody can choose them from outside, a request only starts a run, so a caller can't point the server at any file.
            var rules = RulesFolderLoader.Load(_processing.RulesFolderPath);
            var source = new FolderReadingSource(_processing.ReadingsFolderPath);

            // The repo is scoped (it owns a connection), so every run gets its own scope and the connection is closed at the end.
            using var scope = _scopes.CreateScope();
            var useCase = scope.ServiceProvider.GetRequiredService<ProcessReadingsUseCase>();
            var report = useCase.Execute(
                source,
                rules,
                _processing.AlertCooldown,
                new ProcessLogConfig(_processing.RejectedLineMaxLength, _processing.TimestampFormat));

            _logger.Information($"processing report:{Environment.NewLine}{ProcessReportFormatHelper.Format(report)}");
            return report;
        }
        finally
        {
            _gate.Release();
        }
    }
}
