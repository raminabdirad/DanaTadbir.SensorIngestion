namespace DT.SensorIngestion.Presentation.Common;

public sealed class ApiSettings
{
    public required string AggregateRoute { get; init; }

    public required string ContentType { get; init; }

    public required string DeviceParameter { get; init; }

    public required string MetricParameter { get; init; }

    public required string FromParameter { get; init; }

    public required string ToParameter { get; init; }

    public required string BucketSecondsParameter { get; init; }

    public required string DatabaseParameter { get; init; }

    public required string RequiredMessage { get; init; }

    public required string InvalidTimestampMessage { get; init; }

    public required string InvalidBucketSecondsMessage { get; init; }
}
