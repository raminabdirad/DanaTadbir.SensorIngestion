namespace DT.SensorIngestion.Domain.Rules;

public sealed record RuleEntity(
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