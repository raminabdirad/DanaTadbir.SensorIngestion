namespace DT.SensorIngestion.Domain.Operators;

/// <summary>
/// Event-time scan. Episode starts at the first sample strictly above the threshold
/// and ends at the first sample at or below it. An episode that never drops uses the
/// series' last timestamp. Duration is end minus start. No interpolation.
/// </summary>
public sealed class SustainedAboveOperator : ISeriesOperator
{
    public string Name => "SustainedAbove";

    public IEnumerable<SustainedEpisodeModel> EvaluateSeries(RuleEntity rule, IEnumerable<ReadingEntity> orderedSeries)
    {
        if (rule.Threshold is null || rule.DurationSeconds is null)
            throw new InvalidOperationException($"Rule '{rule.Id}' requires threshold and durationSeconds.");

        var threshold = rule.Threshold.Value;
        var required = TimeSpan.FromSeconds(rule.DurationSeconds.Value);
        // The file is not time-sorted, so I sort again here even though the engine already passes an ordered series. I
        // would rather pay for one extra sort than let this operator silently give wrong answers if someone calls it
        // with unsorted data. Ordering is by event time, then seq, and never by the order of lines in the file.
        var ordered = orderedSeries.OrderBy(r => r.Timestamp).ThenBy(r => r.Seq).ToList();
        var episodes = new List<SustainedEpisodeModel>();

        int? startIndex = null;
        decimal peak = 0;
        var above = new List<ReadingEntity>();

        // I use a batch scan (sort, then walk once) instead of incremental state. This is a file, not a live stream, so the
        // whole series is available and out-of-order rows cannot arrive later. The trade-off is that it would not suit
        // a real-time feed, where a streaming version with per-series state would be needed.
        // Close ends the current episode at the sample that dropped back to or below the threshold. That sample is the end
        // time, so a run that lasts exactly durationSeconds qualifies. I treat "at least" as inclusive, as the task says.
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

        // The series ended while still above the threshold. I close the episode at the last sample, because the task asks
        // for the end of the observed data in that case. I do not guess when it would have ended.
        if (startIndex is not null)
            Close(ordered.Count - 1);

        return episodes;
    }
}
