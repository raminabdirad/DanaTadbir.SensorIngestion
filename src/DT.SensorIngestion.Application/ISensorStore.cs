using DT.SensorIngestion.Domain;

namespace DT.SensorIngestion.Application;

public interface ISensorStore
{
    bool TryInsertReading(Reading reading);

    void ReplaceRuleResults(IReadOnlyList<ReadingEvaluation> evaluations);

    void ReplaceAlerts(IReadOnlyList<Alert> alerts);

    IReadOnlyList<Reading> GetAcceptableReadings(string deviceId, string metric, DateTimeOffset from, DateTimeOffset to);

    int CountReadings();

    int CountAlerts();
}
