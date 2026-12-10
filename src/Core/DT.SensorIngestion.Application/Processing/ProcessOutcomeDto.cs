using DT.SensorIngestion.Domain.Evaluation;

namespace DT.SensorIngestion.Application.Processing;

public sealed record ProcessOutcomeDto(ProcessReportModel Report, IEnumerable<string> LogLines);
