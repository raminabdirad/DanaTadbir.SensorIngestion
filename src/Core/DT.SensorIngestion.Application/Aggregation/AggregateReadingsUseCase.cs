using DT.SensorIngestion.Application.Storage;
using DT.SensorIngestion.Domain.Aggregation;

namespace DT.SensorIngestion.Application.Aggregation;

public sealed class AggregateReadingsUseCase
{
    private readonly ISensorStore _store;

    public AggregateReadingsUseCase(ISensorStore store)
    {
        _store = store;
    }

    public IList<AggregateBucketModel> Execute(
        string deviceId,
        string metric,
        DateTimeOffset from,
        DateTimeOffset to,
        int bucketSeconds)
    {
        var readings = _store.GetAcceptableReadings(deviceId, metric, from, to);
        return AggregationHelper.Bucket(readings, from, to, bucketSeconds);
    }
}
