namespace DT.SensorIngestion.Domain.Operators;

public sealed class SustainedAboveOperator : ISeriesOperator
{
    public string Name => "SustainedAbove";

    public IEnumerable<SustainedEpisodeModel> EvaluateSeries(RuleEntity rule, IEnumerable<ReadingEntity> orderedSeries)
    {
        if (rule.Threshold is null || rule.DurationSeconds is null)
            throw new InvalidOperationException($"Rule '{rule.Id}' requires threshold and durationSeconds.");

        var threshold = rule.Threshold.Value;
        var required = TimeSpan.FromSeconds(rule.DurationSeconds.Value);
        var ordered = orderedSeries.OrderBy(r => r.Timestamp).ThenBy(r => r.Seq).ToList();
        var episodes = new List<SustainedEpisodeModel>();

        int? startIndex = null;
        decimal peak = 0;
        var above = new List<ReadingEntity>();

        void Close(int endIndex)
        {
            if (startIndex is null || above.Count == 0)
            {
                startIndex = null;
                above.Clear();
                return;
            }

            var start = ordered[startIndex.Value];
            var end = ordered[endIndex];
            // Duration is inclusive of the required length ("at least 30 seconds" means >=).
            if (end.Timestamp - start.Timestamp >= required)
            {
                episodes.Add(new SustainedEpisodeModel(
                    rule.Id,
                    start.DeviceId,
                    start.Metric,
                    start.Timestamp,
                    end.Timestamp,
                    peak,
                    above.ToList()));
            }

            startIndex = null;
            above.Clear();
        }

        for (var i = 0; i < ordered.Count; i++)
        {
            var reading = ordered[i];
            if (reading.Value > threshold)
            {
                if (startIndex is null)
                {
                    startIndex = i;
                    peak = reading.Value;
                    above = [reading];
                }
                else
                {
                    if (reading.Value > peak)
                        peak = reading.Value;
                    above.Add(reading);
                }
            }
            else if (startIndex is not null)
            {
                Close(i);
            }
        }

        // Still above at the end of the series: close on the last sample (end of observed data).
        if (startIndex is not null)
            Close(ordered.Count - 1);

        return episodes;
    }
}
