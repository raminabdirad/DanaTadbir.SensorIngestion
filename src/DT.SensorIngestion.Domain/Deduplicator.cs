namespace DT.SensorIngestion.Domain;

public static class Deduplicator
{
    public static IReadOnlyList<Reading> FirstWins(IReadOnlyList<Reading> readings, out int removed)
    {
        var seen = new HashSet<ReadingKey>();
        var kept = new List<Reading>(readings.Count);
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
