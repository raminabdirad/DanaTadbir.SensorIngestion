using System;
using System.Collections.Generic;

namespace DT.SensorIngestion.Domain.Aggregation;

/// <summary>
/// One aggregation over acceptable readings. A new aggregation is a new implementation;
/// <c>AggregateReadingsUseCase</c> does not change.
/// </summary>
public interface IAggregator
{
    IList<AggregateBucketModel> Aggregate(
        IList<ReadingEntity> acceptable,
        DateTimeOffset from,
        DateTimeOffset to,
        int bucketSeconds);
}
