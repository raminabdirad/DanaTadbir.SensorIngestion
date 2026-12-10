using DT.SensorIngestion.Domain;

namespace DT.SensorIngestion.Application;

public sealed record ProcessOutcome(ProcessingReport Report, IReadOnlyList<string> LogLines);
