using System;

namespace DT.SensorIngestion.Domain.Evaluation;

public sealed record AlertEntity(
    string RuleId,
    string DeviceId,
    string Metric,
    DateTimeOffset StartTs,
    DateTimeOffset EndTs,
    decimal Peak);