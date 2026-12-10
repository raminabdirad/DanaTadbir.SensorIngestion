using DT.SensorIngestion.Domain.Readings;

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
