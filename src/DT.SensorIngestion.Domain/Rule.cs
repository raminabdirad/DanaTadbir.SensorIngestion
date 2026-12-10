namespace DT.SensorIngestion.Domain;

public sealed record Rule(
    string Id,
    string Name,
    bool Enabled,
    string Metric,
    string? DeviceId,
    string Operator,
    decimal? Threshold,
    decimal? Min,
    decimal? Max,
    int? DurationSeconds);
