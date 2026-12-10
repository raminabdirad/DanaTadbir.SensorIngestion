using DT.SensorIngestion.Application.Processing;
using DT.SensorIngestion.Domain.Operators;
using DT.SensorIngestion.Domain.Rules;
using DT.SensorIngestion.Infrastructure.Storage;
using DT.SensorIngestion.Presentation.Common;

namespace DT.SensorIngestion.Tests.Processing;

internal static class ProcessRunnerHelper
{
    public static ProcessOutcomeDto Run(SqliteStore store, IList<string> lines, IList<RuleEntity> rules)
    {
        var processing = AppSettings.Load().Processing;
        return new ProcessReadingsUseCase(store, OperatorFactory.Create()).Execute(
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
