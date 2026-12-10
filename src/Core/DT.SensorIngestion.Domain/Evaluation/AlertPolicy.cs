namespace DT.SensorIngestion.Domain.Evaluation;

public static class AlertPolicy
{
    public static IList<AlertEntity> Select(IEnumerable<SustainedEpisodeModel> episodes, TimeSpan cooldown)
    {
        var alerts = new List<AlertEntity>();
        foreach (var group in episodes.GroupBy(e => (e.RuleId, e.DeviceId, e.Metric)))
        {
            // The cooldown is per (rule, device, metric), as the task says, so each group is handled on its own.
            // I measure the gap from the END of the previous alert to the START of the next episode, since the cooldown
            // starts when the earlier condition is over. A gap equal to the cooldown is still suppressed, because the
            // task says "more than" the cooldown. A suppressed episode never moves "previous", so a long chain of
            // short gaps cannot extend the cooldown forever.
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