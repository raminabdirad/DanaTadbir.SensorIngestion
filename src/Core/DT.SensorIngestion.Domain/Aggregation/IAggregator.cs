namespace DT.SensorIngestion.Domain.Aggregation;

public interface IAggregator
{
    IList<AggregateBucketModel> Aggregate(
        IList<ReadingEntity> acceptable,
        DateTimeOffset from,
        DateTimeOffset to,
        int bucketSeconds);
}
