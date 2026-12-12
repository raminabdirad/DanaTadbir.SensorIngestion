namespace DT.SensorIngestion.Domain.Evaluation;

public static class AlertPolicy
{
    public static IList<AlertEntity> Select(IEnumerable<SustainedEpisodeModel> episodes, TimeSpan cooldown)
    {
        var alerts = new List<AlertEntity>();
        foreach (var group in episodes.GroupBy(e => (e.RuleId, e.DeviceId, e.Metric)))
        {
            // Gap is measured from previous alert end to next episode start.
            // A gap equal to the cooldown is still skipped (spec: more than).
            // A skipped episode does not become "previous".
            SustainedEpisodeModel? previous = null;
            foreach (var episode in group.OrderBy(e => e.StartTs).ThenBy(e => e.EndTs))
            {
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
