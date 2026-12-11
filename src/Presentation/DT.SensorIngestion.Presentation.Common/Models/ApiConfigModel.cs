namespace DT.SensorIngestion.Presentation.Common;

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

    /// <summary>Bucket size used when the bucket size parameter is not given.</summary>
    public required int DefaultBucketSeconds { get; init; }
}
