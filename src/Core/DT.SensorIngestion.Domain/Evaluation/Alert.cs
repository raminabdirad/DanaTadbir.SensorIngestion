namespace DT.SensorIngestion.Domain.Evaluation;

public sealed record Alert(
    string RuleId,
    string DeviceId,
    string Metric,
    DateTimeOffset StartTs,
    DateTimeOffset EndTs,
    decimal Peak);