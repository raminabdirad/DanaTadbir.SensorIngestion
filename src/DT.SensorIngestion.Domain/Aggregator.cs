namespace DT.SensorIngestion.Domain;

public static class Aggregator
{
    public static IReadOnlyList<AggregateBucket> Bucket(
        IReadOnlyList<Reading> acceptable,
        DateTimeOffset from,
        DateTimeOffset to,
        int bucketSeconds)
    {
        if (bucketSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(bucketSeconds), "Bucket size must be a positive number of seconds.");

        if (to <= from)
            return [];

        var size = TimeSpan.FromSeconds(bucketSeconds);
        var fullBuckets = (int)((to - from).Ticks / size.Ticks);
        var buckets = new List<AggregateBucket>();
        for (var i = 0; i < fullBuckets; i++)
        {
            var start = from + TimeSpan.FromTicks(size.Ticks * i);
            var end = start + size;
            var values = acceptable
                .Where(r => r.Timestamp >= start && r.Timestamp < end)
                .Select(r => r.Value)
                .ToList();
            if (values.Count == 0)
                continue;

            buckets.Add(new AggregateBucket(
                start,
                values.Count,
                values.Sum() / values.Count,
                values.Min(),
                values.Max()));
        }

        return buckets;
    }
}
