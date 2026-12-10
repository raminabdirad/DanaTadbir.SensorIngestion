namespace DT.SensorIngestion.Tests.Processing;

internal static class ProcessRunnerHelper
{
    public static ProcessReportModel Run(
        SqliteRepo repo,
        IList<string> lines,
        IList<RuleEntity> rules,
        IProcessLogger? logger = null)
    {
        var processing = ConfigLoader.Load().Processing;
        return new ProcessReadingsUseCase(repo, OperatorFactory.Create(), logger ?? new NullProcessLogger()).Execute(
            new LineReadingSource(lines),
            rules,
            processing.AlertCooldown,
            new ProcessLogSettings(processing.RejectedLineMaxLength, processing.TimestampFormat));
    }

    private sealed class NullProcessLogger : IProcessLogger
    {
        public void Information(string message)
        {
        }

        public void Warning(string message)
        {
        }
    }
}
