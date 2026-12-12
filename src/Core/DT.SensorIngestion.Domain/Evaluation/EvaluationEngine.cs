namespace DT.SensorIngestion.Domain.Evaluation;

public sealed record EvaluationOutcomeModel(
    IList<ReadingEvaluationModel> Evaluations,
    IList<ReadingEntity> AcceptableReadings,
    IList<ReadingEntity> UnacceptableReadings,
    IList<SustainedEpisodeModel> QualifyingEpisodes,
    IList<AlertEntity> Alerts,
    int RuleEvaluationsPerformed,
    int RuleViolations);

public static class EvaluationEngine
{
    public static EvaluationOutcomeModel Evaluate(
        IList<ReadingEntity> readings,
        IList<RuleEntity> rules,
        IEnumerable<IOperator> operators,
        TimeSpan cooldown)
    {
        var byName = operators.ToDictionary(o => o.Name, StringComparer.Ordinal);

        // Fail on unknown operators, including disabled rules, so a typo in rules.json is not silent.
        foreach (var rule in rules)
        {
            if (!byName.TryGetValue(rule.Operator, out var known) || known is not (IPointOperator or ISeriesOperator))
                throw new InvalidOperationException($"Rule '{rule.Id}' uses operator '{rule.Operator}', and that operator is not registered.");
        }

        var evaluations = 0;
        var pointViolations = new Dictionary<ReadingKey, List<RuleViolationModel>>();

        foreach (var reading in readings)
        {
            var list = new List<RuleViolationModel>();

            foreach (var rule in rules)
            {
                if (!RuleApplicabilityHelper.CanBeApplied(rule, reading))
                    continue;

                if (!byName.TryGetValue(rule.Operator, out var op) || op is not IPointOperator pointOperator)
                    continue;

                evaluations++;
                var violation = pointOperator.EvaluatePoint(rule, reading);
                if (violation is not null)
                    list.Add(violation);
            }

            pointViolations[reading.Key] = list;
        }

        var episodes = new List<SustainedEpisodeModel>();

        foreach (var series in readings.GroupBy(r => (r.DeviceId, r.Metric)))
        {
            var ordered = series.OrderBy(r => r.Timestamp).ThenBy(r => r.Seq).ToList();

            foreach (var rule in rules)
            {
                if (!RuleApplicabilityHelper.CanBeApplied(rule, series.Key.DeviceId, series.Key.Metric))
                    continue;

                if (!byName.TryGetValue(rule.Operator, out var op) || op is not ISeriesOperator seriesOperator)
                    continue;

                evaluations++;
                episodes.AddRange(seriesOperator.EvaluateSeries(rule, ordered));
            }
        }

        // Episode samples stay unacceptable even when cooldown later suppresses the alert.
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

                list.Add(new(episode.RuleId, reason));
            }
        }

        var results = new List<ReadingEvaluationModel>(readings.Count);
        var acceptable = new List<ReadingEntity>();
        var unacceptable = new List<ReadingEntity>();

        foreach (var reading in readings)
        {
            IList<RuleViolationModel> violations = pointViolations.TryGetValue(reading.Key, out var list) ? list : [];
            var ok = violations.Count == 0;
            results.Add(new ReadingEvaluationModel(reading, ok, violations));

            if (ok)
                acceptable.Add(reading);
            else
                unacceptable.Add(reading);
        }

        var alerts = AlertPolicy.Select(episodes, cooldown);
        var violationCount = results.Sum(r => r.Violations.Count);
        return new(results, acceptable, unacceptable, episodes, alerts, evaluations, violationCount);
    }

    static string SustainedReason(SustainedEpisodeModel episode)
    {
        var seconds = (episode.EndTs - episode.StartTs).TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
        return $"Stayed above threshold from {Format(episode.StartTs)} to {Format(episode.EndTs)} ({seconds}s), peak {episode.Peak.ToString(CultureInfo.InvariantCulture)}.";
    }

    static string Format(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
