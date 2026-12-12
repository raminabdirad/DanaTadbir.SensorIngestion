using DT.SensorIngestion.Api.Models;

namespace DT.SensorIngestion.Api.Processing;

public sealed class ProcessRunCoordinator
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ProcessingConfigModel _processing;
    private readonly IProcessLogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1); // we need this lock because there are two ways to run process: restarting the app and running the process url

    public ProcessRunCoordinator(IServiceScopeFactory scopes, ConfigModel config, IProcessLogger logger)
    {
        _scopes = scopes;
        _processing = config.Processing;
        _logger = logger;
    }

    public ProcessReportModel? TryRun()
    {
        if (!_gate.Wait(0))
            return null;

        try
        {
            var rules = RulesFolderLoader.Load(_processing.RulesFolderPath);
            var source = new FolderReadingSource(_processing.ReadingsFolderPath);

            using var scope = _scopes.CreateScope();
            var useCase = scope.ServiceProvider.GetRequiredService<ProcessReadingsUseCase>();
            var report = useCase.Execute(
                source,
                rules,
                _processing.AlertCooldown,
                new (_processing.RejectedLineMaxLength, _processing.TimestampFormat));

            _logger.Information($"processing report:{Environment.NewLine}{FormatReport(report)}");
            return report;
        }
        finally
        {
            _gate.Release();
        }
    }

    static string FormatReport(ProcessReportModel report) =>
        string.Join(
            Environment.NewLine,
            $"total lines read: {report.TotalLinesRead}",
            $"parsed readings: {report.ParsedReadings}",
            $"stored readings: {report.StoredReadings}",
            $"duplicates removed: {report.DuplicatesRemoved}",
            $"invalid records rejected: {report.InvalidRecordsRejected}",
            $"rules loaded: {report.RulesLoaded}",
            $"rule evaluations performed: {report.RuleEvaluationsPerformed}",
            $"acceptable readings: {report.AcceptableReadings}",
            $"unacceptable readings: {report.UnacceptableReadings}",
            $"rule violations: {report.RuleViolations}",
            $"alerts generated: {report.AlertsGenerated}");
}