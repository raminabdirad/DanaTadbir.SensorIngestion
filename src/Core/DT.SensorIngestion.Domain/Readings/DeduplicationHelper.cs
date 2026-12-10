namespace DT.SensorIngestion.Domain.Readings;

public static class Deduplicator
{
    public static IList<Reading> FirstWins(IEnumerable<Reading> readings, out int removed)
    {
        var seen = new HashSet<ReadingKey>();
        var kept = new List<Reading>();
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
