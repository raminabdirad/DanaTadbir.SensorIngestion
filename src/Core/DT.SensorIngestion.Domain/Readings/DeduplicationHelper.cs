using System.Collections.Generic;

namespace DT.SensorIngestion.Domain.Readings;

public static class DeduplicationHelper
{
    // I picked first-wins.
    // I also did this on database: INSERT OR IGNORE on the same key keeps the first row too
    public static IList<ReadingEntity> FirstWins(IEnumerable<ReadingEntity> readings, out int removed)
    {
        var seen = new HashSet<ReadingKey>();
        var kept = new List<ReadingEntity>();
        removed = 0;
        foreach (var reading in readings)
        {
            if (!seen.Add(reading.Key)) // seen.Add --> true:key doesn't exist     false:key exist
            {
                removed++;
                continue;
            }

            kept.Add(reading);
        }

        return kept;
    }
}