using DT.SensorIngestion.Domain;
using DT.SensorIngestion.Domain.Evaluation;

namespace DT.SensorIngestion.Presentation.Common;

public sealed class ProcessingSettings
{
    public required int AlertCooldownMinutes { get; init; }

    public required int RejectedLineMaxLength { get; init; }

    public required string TimestampFormat { get; init; }

    public required string RejectedLog { get; init; }

    public required string EpisodeLog { get; init; }

    public required string AlertLog { get; init; }

    public required string TotalLinesRead { get; init; }

    public required string ParsedReadings { get; init; }

    public required string StoredReadings { get; init; }

    public required string DuplicatesRemoved { get; init; }

    public required string InvalidRecordsRejected { get; init; }

    public required string RulesLoaded { get; init; }

    public required string RuleEvaluationsPerformed { get; init; }

    public required string AcceptableReadings { get; init; }

    public required string UnacceptableReadings { get; init; }

    public required string RuleViolations { get; init; }

    public required string AlertsGenerated { get; init; }

    public TimeSpan AlertCooldown => TimeSpan.FromMinutes(AlertCooldownMinutes);

    public string FormatReport(ProcessingReportModel report) =>
        string.Join(
            Environment.NewLine,
            string.Format(TotalLinesRead, report.TotalLinesRead),
            string.Format(ParsedReadings, report.ParsedReadings),
            string.Format(StoredReadings, report.StoredReadings),
            string.Format(DuplicatesRemoved, report.DuplicatesRemoved),
            string.Format(InvalidRecordsRejected, report.InvalidRecordsRejected),
            string.Format(RulesLoaded, report.RulesLoaded),
            string.Format(RuleEvaluationsPerformed, report.RuleEvaluationsPerformed),
            string.Format(AcceptableReadings, report.AcceptableReadings),
            string.Format(UnacceptableReadings, report.UnacceptableReadings),
            string.Format(RuleViolations, report.RuleViolations),
            string.Format(AlertsGenerated, report.AlertsGenerated));
}
