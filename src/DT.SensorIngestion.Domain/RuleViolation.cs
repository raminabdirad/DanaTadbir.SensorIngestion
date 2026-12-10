namespace DT.SensorIngestion.Domain;

public sealed record RuleViolation(string RuleId, string Reason);

public sealed record ReadingEvaluation(
    Reading Reading,
    bool Acceptable,
    IReadOnlyList<RuleViolation> Violations);

public sealed record SustainedEpisode(
    string RuleId,
    string DeviceId,
    string Metric,
    DateTimeOffset StartTs,
    DateTimeOffset EndTs,
    decimal Peak,
    IReadOnlyList<Reading> AboveReadings);
