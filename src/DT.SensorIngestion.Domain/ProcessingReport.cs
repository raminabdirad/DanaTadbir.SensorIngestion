namespace DT.SensorIngestion.Domain;

public sealed record ProcessingReport(
    int TotalLinesRead,
    int ParsedReadings,
    int StoredReadings,
    int DuplicatesRemoved,
    int InvalidRecordsRejected,
    int RulesLoaded,
    int RuleEvaluationsPerformed,
    int AcceptableReadings,
    int UnacceptableReadings,
    int RuleViolations,
    int AlertsGenerated)
{
    public string Format() =>
        $"""
        total lines read: {TotalLinesRead}
        parsed readings: {ParsedReadings}
        stored readings: {StoredReadings}
        duplicates removed: {DuplicatesRemoved}
        invalid records rejected: {InvalidRecordsRejected}
        rules loaded: {RulesLoaded}
        rule evaluations performed: {RuleEvaluationsPerformed}
        acceptable readings: {AcceptableReadings}
        unacceptable readings: {UnacceptableReadings}
        rule violations: {RuleViolations}
        alerts generated: {AlertsGenerated}
        """;
}
