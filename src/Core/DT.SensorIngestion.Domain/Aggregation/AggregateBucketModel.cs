using System;

namespace DT.SensorIngestion.Domain.Aggregation;

public sealed record AggregateBucketModel(
    DateTimeOffset BucketStart,
    int Count,
    decimal Average,
    decimal Min,
    decimal Max);
