namespace DT.SensorIngestion.Domain.Aggregation;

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

        var sizeTicks = TimeSpan.FromSeconds(bucketSeconds).Ticks;
        var fromTicks = from.UtcTicks;
        var fullBuckets = (to.UtcTicks - fromTicks) / sizeTicks;
        if (fullBuckets == 0)
            return [];

        var effectiveEndTicks = fromTicks + fullBuckets * sizeTicks;

        // Filter the range before dividing: a reading before "from" gives a negative tick delta,
        // and C# integer division truncates toward zero, which would map it into bucket 0.
        return acceptable
            .Where(r => r.Timestamp.UtcTicks >= fromTicks && r.Timestamp.UtcTicks < effectiveEndTicks)
            .GroupBy(r => (r.Timestamp.UtcTicks - fromTicks) / sizeTicks)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var values = g.Select(r => r.Value).ToList();
                return new AggregateBucketModel(
                    from + TimeSpan.FromTicks(g.Key * sizeTicks),
                    values.Count,
                    values.Sum() / values.Count,
                    values.Min(),
                    values.Max());
            })
            .ToList();
    }
}
