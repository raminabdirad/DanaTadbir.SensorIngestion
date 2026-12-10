using DT.SensorIngestion.Application;
using DT.SensorIngestion.Domain;
using DT.SensorIngestion.Infrastructure;
using DT.SensorIngestion.Presentation.Common;

namespace DT.SensorIngestion.Tests;

internal static class ProcessRunner
{
    public static ProcessOutcome Run(SqliteStore store, IReadOnlyList<string> lines, IReadOnlyList<Rule> rules)
    {
        var processing = AppSettings.Load().Processing;
        return new ProcessReadingsUseCase(store, OperatorSet.Create()).Execute(
            lines,
            rules,
            processing.AlertCooldown,
            new ProcessLogSettings(
                processing.RejectedLineMaxLength,
                processing.TimestampFormat,
                processing.RejectedLog,
                processing.EpisodeLog,
                processing.AlertLog));
    }
}
