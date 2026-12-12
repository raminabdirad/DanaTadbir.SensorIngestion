using System;
using System.Collections.Generic;
using System.Linq;

namespace DT.SensorIngestion.Domain.Evaluation;

public static class AlertPolicy
{
    public static IList<AlertEntity> Select(IEnumerable<SustainedEpisodeModel> episodes, TimeSpan cooldown)
    {
        var alerts = new List<AlertEntity>();
        foreach (var group in episodes.GroupBy(e => (e.RuleId, e.DeviceId, e.Metric)))
        {
            // Cooldown is per (rule, device, metric), so I handle each group alone.
            // I measure the gap from the END of the last alert to the START of the next episode.
            // I think this is the natural way, the cooldown begins when the old problem is over.
            // A gap exactly equal to the cooldown is still skipped (the task says "more than").
            // A skipped episode does not move "previous", so many small gaps can't keep the cooldown alive forever.
            SustainedEpisodeModel? previous = null;
            foreach (var episode in group.OrderBy(e => e.StartTs).ThenBy(e => e.EndTs)) {
                if (previous is not null && episode.StartTs - previous.EndTs <= cooldown)
                    continue;

                alerts.Add(new(
                    episode.RuleId,
                    episode.DeviceId,
                    episode.Metric,
                    episode.StartTs,
                    episode.EndTs,
                    episode.Peak));
                previous = episode;
            }
        }

        return alerts;
    }
}