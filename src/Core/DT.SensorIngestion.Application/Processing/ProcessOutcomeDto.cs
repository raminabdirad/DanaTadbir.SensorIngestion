using DT.SensorIngestion.Domain.Evaluation;

namespace DT.SensorIngestion.Application.Processing;

public sealed record ProcessOutcomeDto(ProcessingReportModel Report, IEnumerable<string> LogLines);
