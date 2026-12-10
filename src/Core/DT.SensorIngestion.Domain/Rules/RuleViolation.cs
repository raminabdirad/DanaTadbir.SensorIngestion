using DT.SensorIngestion.Domain.Readings;

namespace DT.SensorIngestion.Domain.Rules;

public sealed record RuleViolation(string RuleId, string Reason);

public sealed record ReadingEvaluation(
    Reading Reading,
    bool Acceptable,
    IList<RuleViolation> Violations);

public sealed record SustainedEpisode(
    string RuleId,
    string DeviceId,
    string Metric,
    DateTimeOffset StartTs,
    DateTimeOffset EndTs,
    decimal Peak,
    IList<Reading> AboveReadings);
