namespace DT.SensorIngestion.Domain.Readings;

public static class DeduplicationHelper
{
    // I chose first-wins because the key (deviceId, metric, ts, seq) already identifies one event, so a repeat is a
    // re-delivery of the same event and adds nothing. It also matches the database, where INSERT OR IGNORE on the same
    // key keeps the first row, so a second run of the same file gives the same stored data. Last-wins would only be
    // better if the source marked corrections, and this file has no such marker. One pass with a hash set is enough.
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
