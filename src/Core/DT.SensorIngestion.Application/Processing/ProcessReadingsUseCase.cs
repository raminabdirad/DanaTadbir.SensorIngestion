using System.Globalization;
using DT.SensorIngestion.Application.Storage;
using DT.SensorIngestion.Domain.Evaluation;
using DT.SensorIngestion.Domain.Operators;
using DT.SensorIngestion.Domain.Readings;
using DT.SensorIngestion.Domain.Rules;

namespace DT.SensorIngestion.Application.Processing;

public sealed class ProcessReadingsUseCase
{
    readonly ISensorStore _store;
    readonly IEnumerable<IOperator> _operators;

    public ProcessReadingsUseCase(ISensorStore store, IEnumerable<IOperator> operators)
    {
        _store = store;
        _operators = operators;
    }

    public ProcessOutcomeDto Execute(IList<string> lines, IList<RuleEntity> rules, TimeSpan alertCooldown, ProcessLogSettings logs)
    {
        var parsed = 0;
        var invalid = 0;
        var valid = new List<ReadingEntity>();
        var logLines = new List<string>();

        foreach (var line in lines)
        {
            var result = ReadingParser.Parse(line);
            if (!result.ParsedJson || result.Reading is null)
            {
                invalid++;
                logLines.Add(string.Format(logs.RejectedLog, result.Reason, Trim(line, logs.RejectedLineMaxLength)));
                if (result.ParsedJson)
                    parsed++;
                continue;
            }

            parsed++;
            valid.Add(result.Reading);
        }

        var stored = DeduplicationHelper.FirstWins(valid, out var removed);
        foreach (var reading in stored)
            _store.TryInsertReading(reading);

        var evaluation = EvaluationEngine.Evaluate(stored, rules, _operators, alertCooldown);
        _store.ReplaceRuleResults(evaluation.Evaluations);
        _store.ReplaceAlerts(evaluation.Alerts);

        foreach (var episode in evaluation.QualifyingEpisodes)
        {
            logLines.Add(string.Format(
                logs.EpisodeLog,
                episode.RuleId,
                episode.DeviceId,
                episode.Metric,
                Format(episode.StartTs, logs.TimestampFormat),
                Format(episode.EndTs, logs.TimestampFormat),
                episode.Peak.ToString(CultureInfo.InvariantCulture)));
        }

        foreach (var alert in evaluation.Alerts)
        {
            logLines.Add(string.Format(
                logs.AlertLog,
                alert.RuleId,
                alert.DeviceId,
                alert.Metric,
                Format(alert.StartTs, logs.TimestampFormat),
                Format(alert.EndTs, logs.TimestampFormat),
                alert.Peak.ToString(CultureInfo.InvariantCulture)));
        }

        var acceptable = evaluation.Evaluations.Count(e => e.Acceptable);
        var report = new ProcessingReportModel(
            lines.Count,
            parsed,
            stored.Count,
            removed,
            invalid,
            rules.Count,
            evaluation.RuleEvaluationsPerformed,
            acceptable,
            evaluation.Evaluations.Count - acceptable,
            evaluation.RuleViolations,
            evaluation.Alerts.Count);

        return new ProcessOutcomeDto(report, logLines);
    }

    static string Trim(string line, int maxLength) => line.Length <= maxLength ? line : line[..maxLength];

    static string Format(DateTimeOffset timestamp, string format) =>
        timestamp.ToUniversalTime().ToString(format, CultureInfo.InvariantCulture);
}