using DT.SensorIngestion.Domain.Rules;

namespace DT.SensorIngestion.Domain.Evaluation;

public static class AlertPolicy
{
    public static IList<Alert> Select(IEnumerable<SustainedEpisode> episodes, TimeSpan cooldown)
    {
        var alerts = new List<Alert>();
        foreach (var group in episodes.GroupBy(e => (e.RuleId, e.DeviceId, e.Metric)))
        {
            SustainedEpisode? previous = null;
            foreach (var episode in group.OrderBy(e => e.StartTs).ThenBy(e => e.EndTs))
            {
                if (previous is null || episode.StartTs - previous.EndTs > cooldown)
                {
                    alerts.Add(new Alert(
                        episode.RuleId,
                        episode.DeviceId,
                        episode.Metric,
                        episode.StartTs,
                        episode.EndTs,
                        episode.Peak));
                    previous = episode;
                }
            }
        }

        return alerts;
    }
}