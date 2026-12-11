namespace DT.SensorIngestion.Application.Repo;

public interface ISensorRepo
{
    bool TryInsertReading(ReadingEntity reading);

    void ReplaceRuleResults(
        IEnumerable<ReadingEvaluationModel> evaluations,
        IList<ReadingEntity> acceptable,
        IList<ReadingEntity> unacceptable);

    void ReplaceAlerts(IEnumerable<AlertEntity> alerts);

    IList<ReadingEntity> GetAcceptableReadings(string deviceId, string metric, DateTimeOffset from, DateTimeOffset to);

    IList<ReadingEntity> GetUnacceptableReadings(string deviceId, string metric, DateTimeOffset from, DateTimeOffset to);

    IList<AlertEntity> GetAlerts();

    int CountReadings();

    int CountAlerts();
}
