using DT.SensorIngestion.Domain.Evaluation;
using DT.SensorIngestion.Domain.Readings;
using DT.SensorIngestion.Domain.Rules;

namespace DT.SensorIngestion.Application.Repo;

public interface ISensorRepo
{
    bool TryInsertReading(ReadingEntity reading);

    void ReplaceRuleResults(IEnumerable<ReadingEvaluationModel> evaluations);

    void ReplaceAlerts(IEnumerable<AlertEntity> alerts);

    IList<ReadingEntity> GetAcceptableReadings(string deviceId, string metric, DateTimeOffset from, DateTimeOffset to);

    IList<AlertEntity> GetAlerts();

    int CountReadings();

    int CountAlerts();
}
