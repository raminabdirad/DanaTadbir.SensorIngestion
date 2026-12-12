using System;
using System.Collections.Generic;
using System.Linq;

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
        // The file is not sorted by time, so I sort here again, even if the engine already did it.
        // One extra sort is cheap. A wrong answer from unsorted data is not.
        // I sort by event time, then seq. Never by the line order in the file.
        var ordered = orderedSeries.OrderBy(r => r.Timestamp).ThenBy(r => r.Seq).ToList();
        var episodes = new List<SustainedEpisodeModel>();

        int? startIndex = null;
        decimal peak = 0;
        var above = new List<ReadingEntity>();

        // I do a batch scan: sort first, then walk the series once. We read a file, not a live stream,
        // so all the data is here and nothing arrives late. The downside: this would not work for a real-time feed.
        // For that we would need a streaming version with state per series.
        // Close() ends the episode at the sample that went back to the threshold or lower.
        // "At least 30 seconds" includes exactly 30, so I use >=.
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

        // The data ended while the value was still high. I close the episode at the last sample,
        // because the task says "end of the observed data". I don't guess when it would really end.
        if (startIndex is not null)
            Close(ordered.Count - 1);

        return episodes;
    }
}
