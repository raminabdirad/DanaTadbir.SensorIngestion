namespace DT.SensorIngestion.Application.Aggregation;

public sealed class AggregateReadingsUseCase
{
    private readonly ISensorRepo _repo;
    private readonly IAggregator _aggregator;

    public AggregateReadingsUseCase(ISensorRepo repo, IAggregator aggregator)
    {
        _repo = repo;
        _aggregator = aggregator;
    }

    /// <summary>
    /// Buckets the acceptable readings of one device and metric. A missing <paramref name="from"/> starts at
    /// the first reading. A missing <paramref name="to"/> ends after the bucket that holds the last reading,
    /// so an open-ended request returns every reading, including a partial last bucket.
    /// </summary>
    public IList<AggregateBucketModel> Execute(
        string deviceId,
        string metric,
        DateTimeOffset? from,
        DateTimeOffset? to,
        int bucketSeconds)
    {
        // If from or to is missing, I use the widest range and narrow it using the data below.
        // So "no parameters" means "everything", and I don't need an extra query for first/last reading.
        var readings = _repo.GetAcceptableReadings(
            deviceId,
            metric,
            from ?? DateTimeOffset.MinValue,
            to ?? DateTimeOffset.MaxValue);
        if (readings.Count == 0)
            return [];

        var start = from ?? readings[0].Timestamp;
        var end = to ?? EndOfBucketHolding(readings[^1].Timestamp, start, bucketSeconds);
        return _aggregator.Aggregate(readings, start, end, bucketSeconds);
    }

    // With no "to", I go up to the end of the bucket that holds the last reading.
    // Otherwise the "drop the partial tail" rule would lose it, and the caller never asked for that.
    private static DateTimeOffset EndOfBucketHolding(DateTimeOffset last, DateTimeOffset start, int bucketSeconds)
    {
        var size = TimeSpan.FromSeconds(bucketSeconds);
        var buckets = (last - start).Ticks / size.Ticks + 1;
        return start + TimeSpan.FromTicks(size.Ticks * buckets);
    }
}
