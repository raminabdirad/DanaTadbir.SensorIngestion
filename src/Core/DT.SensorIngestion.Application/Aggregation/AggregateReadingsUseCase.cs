using DT.SensorIngestion.Application.Repo;
using DT.SensorIngestion.Domain.Aggregation;

namespace DT.SensorIngestion.Application.Aggregation;

public sealed class AggregateReadingsUseCase
{
    private readonly ISensorRepo _repo;

    public AggregateReadingsUseCase(ISensorRepo repo)
    {
        _repo = repo;
    }

    public IList<AggregateBucketModel> Execute(
        string deviceId,
        string metric,
        DateTimeOffset from,
        DateTimeOffset to,
        int bucketSeconds)
    {
        var readings = _repo.GetAcceptableReadings(deviceId, metric, from, to);
        return AggregationHelper.Bucket(readings, from, to, bucketSeconds);
    }
}
