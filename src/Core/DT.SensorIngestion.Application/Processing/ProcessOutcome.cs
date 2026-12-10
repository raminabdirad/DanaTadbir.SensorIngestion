using DT.SensorIngestion.Domain.Evaluation;

namespace DT.SensorIngestion.Application.Processing;

public sealed record ProcessOutcome(ProcessingReport Report, IEnumerable<string> LogLines);
