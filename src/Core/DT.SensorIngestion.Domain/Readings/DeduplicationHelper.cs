namespace DT.SensorIngestion.Domain.Readings;

public static class DeduplicationHelper
{
    // I picked first-wins. The key (deviceId, metric, ts, seq) is one event, so a repeat is just the same event sent again.
    // It also matches the database: INSERT OR IGNORE on the same key keeps the first row too,
    // so running the same file twice gives the same data.
    // Last-wins would make sense only if the file marked corrections, but it doesn't.
    // One pass and a hash set is enough.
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
