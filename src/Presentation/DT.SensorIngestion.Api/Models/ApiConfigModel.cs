namespace DT.SensorIngestion.Api.Models;

public sealed class ApiConfigModel
{
    public required string AggregateRoute { get; init; }

    public required string AlertsRoute { get; init; }

    public required string ProcessRoute { get; init; }

    public required string ContentType { get; init; }

    public required string DeviceParameter { get; init; }

    public required string MetricParameter { get; init; }

    public required string RuleParameter { get; init; }

    public required string FromParameter { get; init; }

    public required string ToParameter { get; init; }

    public required string BucketSecondsParameter { get; init; }

    public required int DefaultBucketSeconds { get; init; }
}