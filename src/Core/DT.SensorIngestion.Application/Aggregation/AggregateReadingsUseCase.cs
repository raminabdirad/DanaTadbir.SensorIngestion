namespace DT.SensorIngestion.Application.Aggregation;

public sealed class AggregateReadingsUseCase
{
    readonly ISensorRepo _repo;
    readonly IAggregator _aggregator;

    public AggregateReadingsUseCase(ISensorRepo repo, IAggregator aggregator)
    {
        _repo = repo;
        _aggregator = aggregator;
    }

    public IList<AggregateBucketModel> Execute(
        string deviceId,
        string metric,
        DateTimeOffset? from,
        DateTimeOffset? to,
        int bucketSeconds)
    {
        var readings = _repo.GetAcceptableReadings(
            deviceId,
            metric,
            from ?? DateTimeOffset.MinValue,
            to ?? DateTimeOffset.MaxValue);
        if (readings.Count == 0)
            return [];

        var start = from ?? readings[0].Timestamp;


        // Without an explicit "to", include the bucket that holds the last reading.
        var end = to ?? EndOfBucketHolding(readings[^1].Timestamp, start, bucketSeconds);
        return _aggregator.Aggregate(readings, start, end, bucketSeconds);
    }

    static DateTimeOffset EndOfBucketHolding(DateTimeOffset last, DateTimeOffset start, int bucketSeconds)
    {
        var size = TimeSpan.FromSeconds(bucketSeconds);
        var buckets = (last - start).Ticks / size.Ticks + 1;
        return start + TimeSpan.FromTicks(size.Ticks * buckets);
    }
}