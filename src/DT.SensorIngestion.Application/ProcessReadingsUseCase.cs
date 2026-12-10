using System.Globalization;
using DT.SensorIngestion.Domain;

namespace DT.SensorIngestion.Application;

public sealed class ProcessReadingsUseCase
{
    private readonly ISensorStore _store;
    private readonly IReadOnlyList<IOperator> _operators;

    public ProcessReadingsUseCase(ISensorStore store, IReadOnlyList<IOperator> operators)
    {
        _store = store;
        _operators = operators;
    }

    public ProcessOutcome Execute(IReadOnlyList<string> lines, IReadOnlyList<Rule> rules)
    {
        var parsed = 0;
        var invalid = 0;
        var valid = new List<Reading>();
        var logs = new List<string>();

        foreach (var line in lines)
        {
            var result = ReadingParser.Parse(line);
            if (!result.ParsedJson || result.Reading is null)
            {
                invalid++;
                logs.Add($"WARN rejected: {result.Reason} line={Trim(line)}");
                if (result.ParsedJson)
                    parsed++;
                continue;
            }

            parsed++;
            valid.Add(result.Reading);
        }

        var stored = Deduplicator.FirstWins(valid, out var removed);
        foreach (var reading in stored)
            _store.TryInsertReading(reading);

        var evaluation = EvaluationEngine.Evaluate(stored, rules, _operators, AlertPolicy.DefaultCooldown);
        _store.ReplaceRuleResults(evaluation.Evaluations);
        _store.ReplaceAlerts(evaluation.Alerts);

        foreach (var episode in evaluation.QualifyingEpisodes)
        {
            logs.Add(
                $"INFO sustained episode rule={episode.RuleId} device={episode.DeviceId} metric={episode.Metric} start={Format(episode.StartTs)} end={Format(episode.EndTs)} peak={episode.Peak.ToString(CultureInfo.InvariantCulture)}");
        }

        foreach (var alert in evaluation.Alerts)
        {
            logs.Add(
                $"INFO alert raised rule={alert.RuleId} device={alert.DeviceId} metric={alert.Metric} start={Format(alert.StartTs)} end={Format(alert.EndTs)} peak={alert.Peak.ToString(CultureInfo.InvariantCulture)}");
        }

        var acceptable = evaluation.Evaluations.Count(e => e.Acceptable);
        var report = new ProcessingReport(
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

        return new ProcessOutcome(report, logs);
    }

    private static string Trim(string line) => line.Length <= 80 ? line : line[..80];

    private static string Format(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
