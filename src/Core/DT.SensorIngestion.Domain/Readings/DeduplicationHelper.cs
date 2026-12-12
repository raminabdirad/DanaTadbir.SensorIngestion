namespace DT.SensorIngestion.Domain.Readings;

public static class DeduplicationHelper
{
    public static IList<ReadingEntity> FirstWins(IEnumerable<ReadingEntity> readings, out int removed)
    {
        var seen = new HashSet<ReadingKey>();
        var kept = new List<ReadingEntity>();
        removed = 0;
        foreach (var reading in readings)
        {
            if (!seen.Add(reading.Key))
            {
                removed++;
                continue;
            }

            kept.Add(reading);
        }

        return kept;
    }
}
