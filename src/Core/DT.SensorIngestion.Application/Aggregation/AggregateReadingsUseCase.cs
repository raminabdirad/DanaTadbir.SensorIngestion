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
        // When the caller leaves out from or to, I use the widest possible range and narrow it from the data below. That
        // lets "no parameters" mean "everything" without a second query to find the first and last reading.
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

    // With an open end I round up to the end of the bucket that contains the last reading. I do this so the last
    // reading is not lost to the "drop the partial tail" rule when the caller never asked for a specific end.
    private static DateTimeOffset EndOfBucketHolding(DateTimeOffset last, DateTimeOffset start, int bucketSeconds)
    {
        var size = TimeSpan.FromSeconds(bucketSeconds);
        var buckets = (last - start).Ticks / size.Ticks + 1;
        return start + TimeSpan.FromTicks(size.Ticks * buckets);
    }
}
