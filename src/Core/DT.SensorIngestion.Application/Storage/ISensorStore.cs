using DT.SensorIngestion.Domain.Evaluation;
using DT.SensorIngestion.Domain.Readings;
using DT.SensorIngestion.Domain.Rules;

namespace DT.SensorIngestion.Application.Storage;

public interface ISensorStore
{
    bool TryInsertReading(Reading reading);

    void ReplaceRuleResults(IEnumerable<ReadingEvaluation> evaluations);

    void ReplaceAlerts(IEnumerable<Alert> alerts);

    IList<Reading> GetAcceptableReadings(string deviceId, string metric, DateTimeOffset from, DateTimeOffset to);

    int CountReadings();

    int CountAlerts();
}
