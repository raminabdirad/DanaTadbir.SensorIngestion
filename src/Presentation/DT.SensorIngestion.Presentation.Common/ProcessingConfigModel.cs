using DT.SensorIngestion.Domain.Evaluation;

namespace DT.SensorIngestion.Presentation.Common;

public sealed class ProcessingConfigModel
{
    public required int AlertCooldownMinutes { get; init; }

    public required int RejectedLineMaxLength { get; init; }

    public required string TimestampFormat { get; init; }

    public TimeSpan AlertCooldown => TimeSpan.FromMinutes(AlertCooldownMinutes);

    public string FormatReport(ProcessReportModel report) =>
        string.Join(
            Environment.NewLine,
            $"total lines read: {report.TotalLinesRead}",
            $"parsed readings: {report.ParsedReadings}",
            $"stored readings: {report.StoredReadings}",
            $"duplicates removed: {report.DuplicatesRemoved}",
            $"invalid records rejected: {report.InvalidRecordsRejected}",
            $"rules loaded: {report.RulesLoaded}",
            $"rule evaluations performed: {report.RuleEvaluationsPerformed}",
            $"acceptable readings: {report.AcceptableReadings}",
            $"unacceptable readings: {report.UnacceptableReadings}",
            $"rule violations: {report.RuleViolations}",
            $"alerts generated: {report.AlertsGenerated}");
}
