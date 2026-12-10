namespace DT.SensorIngestion.Domain.Evaluation;

public sealed record EvaluationOutcomeModel(
	IList<ReadingEvaluationModel> Evaluations,
	IList<SustainedEpisodeModel> QualifyingEpisodes,
	IList<AlertEntity> Alerts,
	int RuleEvaluationsPerformed,
	int RuleViolations);

public static class EvaluationEngine {
	public static EvaluationOutcomeModel Evaluate(IList<ReadingEntity> readings, IList<RuleEntity> rules, IEnumerable<IOperator> operators, TimeSpan cooldown) {
		// I look operators up by name from a dictionary instead of switching on the name here. That is what keeps the
		// engine closed to change: a new operator only has to be registered, and this method never learns its name.
		var byName = operators.ToDictionary(o => o.Name, StringComparer.Ordinal);
		var evaluations = 0;
		var pointViolations = new Dictionary<ReadingKey, List<RuleViolationModel>>();

		foreach (var reading in readings) {
			var list = new List<RuleViolationModel>();

			foreach (var rule in rules) {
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

		// I run the stateful rules in a second pass, once per (device, metric) series, because they need all the readings
		// of a series together. The first pass above only sees one reading at a time.
		var episodes = new List<SustainedEpisodeModel>();

		foreach (var series in readings.GroupBy(r => (r.DeviceId, r.Metric))) {
			var ordered = series.OrderBy(r => r.Timestamp).ThenBy(r => r.Seq).ToList();

			foreach (var rule in rules) {
				if (!RuleApplicabilityHelper.CanBeApplied(rule, series.Key.DeviceId, series.Key.Metric))
					continue;

				if (!byName.TryGetValue(rule.Operator, out var op) || op is not ISeriesOperator seriesOperator)
					continue;

				evaluations++;
				episodes.AddRange(seriesOperator.EvaluateSeries(rule, ordered));
			}
		}

		// I mark every reading inside a qualifying episode as unacceptable, including episodes whose alert is later
		// suppressed by the cooldown. The cooldown only limits how many alerts I raise. It does not change whether the
		// data was out of range. Alerts come from AlertPolicy, below, and not from these per-reading marks.
		foreach (var episode in episodes) {
			var reason = SustainedReason(episode);

			foreach (var reading in episode.AboveReadings) {
				if (!pointViolations.TryGetValue(reading.Key, out var list)) {
					list = [];
					pointViolations[reading.Key] = list;
				}

				list.Add(new(episode.RuleId, reason));
			}
		}

		var results = readings
			.Select(reading => {
				IList<RuleViolationModel> violations = pointViolations.TryGetValue(reading.Key, out var list) ? list : [];
				return new ReadingEvaluationModel(reading, violations.Count == 0, violations);
			})
			.ToList();

		var alerts = AlertPolicy.Select(episodes, cooldown);
		var violationCount = results.Sum(r => r.Violations.Count);
		return new(results, episodes, alerts, evaluations, violationCount);
	}

	static string SustainedReason(SustainedEpisodeModel episode) {
		var seconds = (episode.EndTs - episode.StartTs).TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
		return $"Stayed above threshold from {Format(episode.StartTs)} to {Format(episode.EndTs)} ({seconds}s), peak {episode.Peak.ToString(CultureInfo.InvariantCulture)}.";
	}

	static string Format(DateTimeOffset timestamp) => timestamp.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}