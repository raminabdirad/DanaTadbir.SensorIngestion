using System;
using System.Collections.Generic;

namespace DT.SensorIngestion.Domain.Rules;

public sealed record RuleViolationModel(string RuleId, string Reason);

public sealed record ReadingEvaluationModel(
    ReadingEntity Reading,
    bool Acceptable,
    IList<RuleViolationModel> Violations);

public sealed record SustainedEpisodeModel(
    string RuleId,
    string DeviceId,
    string Metric,
    DateTimeOffset StartTs,
    DateTimeOffset EndTs,
    decimal Peak,
    IList<ReadingEntity> AboveReadings);