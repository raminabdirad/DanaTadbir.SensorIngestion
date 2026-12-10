namespace DT.SensorIngestion.Domain;

public sealed record Alert(
    string RuleId,
    string DeviceId,
    string Metric,
    DateTimeOffset StartTs,
    DateTimeOffset EndTs,
    decimal Peak);
