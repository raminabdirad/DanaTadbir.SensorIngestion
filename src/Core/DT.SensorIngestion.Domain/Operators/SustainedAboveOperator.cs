using DT.SensorIngestion.Domain.Readings;
using DT.SensorIngestion.Domain.Rules;

namespace DT.SensorIngestion.Domain.Operators;

/// <summary>
/// Event-time scan. Episode starts at the first sample strictly above the threshold
/// and ends at the first sample at or below it. An episode that never drops uses the
/// series' last timestamp. Duration is end minus start. No interpolation.
/// </summary>
public sealed class SustainedAboveOperator : IOperator
{
    public string Name => "SustainedAbove";
    public bool IsStateful => true;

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

        if (startIndex is not null)
            Close(ordered.Count - 1);

        return episodes;
    }
}
