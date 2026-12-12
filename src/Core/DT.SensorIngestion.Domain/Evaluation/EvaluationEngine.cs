using System;
using System.Collections.Generic;
using System.Linq;

namespace DT.SensorIngestion.Domain.Evaluation;

public sealed record EvaluationOutcomeModel(
	IList<ReadingEvaluationModel> Evaluations,
	IList<ReadingEntity> AcceptableReadings,
	IList<ReadingEntity> UnacceptableReadings,
	IList<SustainedEpisodeModel> QualifyingEpisodes,
	IList<AlertEntity> Alerts,
	int RuleEvaluationsPerformed,
	int RuleViolations);

public static class EvaluationEngine {
	public static EvaluationOutcomeModel Evaluate(IList<ReadingEntity> readings, IList<RuleEntity> rules, IEnumerable<IOperator> operators, TimeSpan cooldown) {
		// lookup by name, so this method doesnt grow when an operator is added
		var byName = operators.ToDictionary(o => o.Name, StringComparer.Ordinal);

		// unknown name used to be skipped. that hid typos in rules.json (rule counted as loaded, never ran).
		// now it fails the run. disabled rules too, otherwise the typo shows up only after someone enables it.
		foreach (var rule in rules) {
			if (!byName.TryGetValue(rule.Operator, out var known) || known is not (IPointOperator or ISeriesOperator))
				throw new InvalidOperationException($"Rule '{rule.Id}' uses operator '{rule.Operator}', and that operator is not registered.");
		}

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

		// Second pass for the stateful rules. They need all readings of one (device, metric) together,
		// but the first pass above sees only one reading at a time.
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

		// Every reading inside a long-enough episode is marked unacceptable. This includes episodes where the
		// alert is skipped later because of the cooldown. The cooldown only limits the alerts.
		// The data was still bad. Alerts come from AlertPolicy below, not from these marks.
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

		var results = new List<ReadingEvaluationModel>(readings.Count);
		var acceptable = new List<ReadingEntity>();
		var unacceptable = new List<ReadingEntity>();

		foreach (var reading in readings) {
			IList<RuleViolationModel> violations = pointViolations.TryGetValue(reading.Key, out var list) ? list : [];
			var ok = violations.Count == 0;
			results.Add(new ReadingEvaluationModel(reading, ok, violations));

			// two lists, not a flag you filter later. aggregation only ever sees the first one.
			if (ok)
				acceptable.Add(reading);
			else
				unacceptable.Add(reading);
		}

		var alerts = AlertPolicy.Select(episodes, cooldown);
		var violationCount = results.Sum(r => r.Violations.Count);
		return new(results, acceptable, unacceptable, episodes, alerts, evaluations, violationCount);
	}

	static string SustainedReason(SustainedEpisodeModel episode) {
		var seconds = (episode.EndTs - episode.StartTs).TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
		return $"Stayed above threshold from {Format(episode.StartTs)} to {Format(episode.EndTs)} ({seconds}s), peak {episode.Peak.ToString(CultureInfo.InvariantCulture)}.";
	}

	static string Format(DateTimeOffset timestamp) => timestamp.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}