namespace DT.SensorIngestion.Domain.Aggregation;

/// <summary>Equally sized, non-overlapping buckets. Empty buckets are omitted. A partial tail is omitted.</summary>
public sealed class TimeBucketAggregator : IAggregator
{
    public IList<AggregateBucketModel> Aggregate(
        IList<ReadingEntity> acceptable,
        DateTimeOffset from,
        DateTimeOffset to,
        int bucketSeconds)
    {
        if (bucketSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(bucketSeconds), "Bucket size must be a positive number of seconds.");

        if (to <= from)
            return [];

        // Buckets have a fixed size and start at "from" (not at clock boundaries), so the caller decides the grid.
        // I drop the last partial bucket, because the spec says equal-size buckets inside [from, to).
        // A half bucket next to full ones would look the same, but it is not, so I prefer to skip it.
        // I count in ticks to avoid rounding problems.
        var size = TimeSpan.FromSeconds(bucketSeconds);
        var fullBuckets = (int)((to - from).Ticks / size.Ticks);
        var buckets = new List<AggregateBucketModel>();
        for (var i = 0; i < fullBuckets; i++)
        {
            var start = from + TimeSpan.FromTicks(size.Ticks * i);
            var end = start + size;
            var values = acceptable
                .Where(r => r.Timestamp >= start && r.Timestamp < end)
                .Select(r => r.Value)
                .ToList();
            // Empty buckets are skipped (the task allows it). They have no average, min or max,
            // and zeros would be misleading. A gap in the result just means "no good readings here".
            if (values.Count == 0)
                continue;

            buckets.Add(new AggregateBucketModel(
                start,
                values.Count,
                values.Sum() / values.Count,
                values.Min(),
                values.Max()));
        }

        return buckets;
    }
}
