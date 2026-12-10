using System.Globalization;

namespace DT.SensorIngestion.Domain;

public sealed record EvaluationOutcome(
    IReadOnlyList<ReadingEvaluation> Evaluations,
    IReadOnlyList<SustainedEpisode> QualifyingEpisodes,
    IReadOnlyList<Alert> Alerts,
    int RuleEvaluationsPerformed,
    int RuleViolations);

public static class EvaluationEngine
{
    public static EvaluationOutcome Evaluate(
        IReadOnlyList<Reading> readings,
        IReadOnlyList<Rule> rules,
        IReadOnlyList<IOperator> operators,
        TimeSpan cooldown)
    {
        var byName = operators.ToDictionary(o => o.Name, StringComparer.Ordinal);
        var evaluations = 0;
        var pointViolations = new Dictionary<ReadingKey, List<RuleViolation>>();

        foreach (var reading in readings)
        {
            var list = new List<RuleViolation>();
            foreach (var rule in rules)
            {
                if (!RuleApplicability.Applies(rule, reading))
                    continue;
                if (!byName.TryGetValue(rule.Operator, out var op) || op.IsStateful)
                    continue;

                evaluations++;
                var violation = op.EvaluatePoint(rule, reading);
                if (violation is not null)
                    list.Add(violation);
            }

            pointViolations[reading.Key] = list;
        }

        var episodes = new List<SustainedEpisode>();
        foreach (var series in readings.GroupBy(r => (r.DeviceId, r.Metric)))
        {
            var ordered = series.OrderBy(r => r.Timestamp).ThenBy(r => r.Seq).ToList();
            foreach (var rule in rules)
            {
                if (!RuleApplicability.AppliesToSeries(rule, series.Key.DeviceId, series.Key.Metric))
                    continue;
                if (!byName.TryGetValue(rule.Operator, out var op) || !op.IsStateful)
                    continue;

                evaluations++;
                episodes.AddRange(op.EvaluateSeries(rule, ordered));
            }
        }

        foreach (var episode in episodes)
        {
            var reason = SustainedReason(episode);
            foreach (var reading in episode.AboveReadings)
            {
                if (!pointViolations.TryGetValue(reading.Key, out var list))
                {
                    list = [];
                    pointViolations[reading.Key] = list;
                }

                list.Add(new RuleViolation(episode.RuleId, reason));
            }
        }

        var results = readings
            .Select(reading =>
            {
                var violations = pointViolations.TryGetValue(reading.Key, out var list)
                    ? (IReadOnlyList<RuleViolation>)list
                    : [];
                return new ReadingEvaluation(reading, violations.Count == 0, violations);
            })
            .ToList();

        var alerts = AlertPolicy.Select(episodes, cooldown);
        var violationCount = results.Sum(r => r.Violations.Count);
        return new EvaluationOutcome(results, episodes, alerts, evaluations, violationCount);
    }

    private static string SustainedReason(SustainedEpisode episode)
    {
        var seconds = (episode.EndTs - episode.StartTs).TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
        return $"Stayed above threshold from {Format(episode.StartTs)} to {Format(episode.EndTs)} ({seconds}s), peak {episode.Peak.ToString(CultureInfo.InvariantCulture)}.";
    }

    private static string Format(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
