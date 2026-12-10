namespace DT.SensorIngestion.Domain;

public sealed record AggregateBucket(
    DateTimeOffset BucketStart,
    int Count,
    decimal Average,
    decimal Min,
    decimal Max);
