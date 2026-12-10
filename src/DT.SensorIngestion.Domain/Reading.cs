namespace DT.SensorIngestion.Domain;

public sealed record Reading(
    string DeviceId,
    string Metric,
    DateTimeOffset Timestamp,
    decimal Value,
    int Seq)
{
    public ReadingKey Key => new(DeviceId, Metric, Timestamp, Seq);
}

public readonly record struct ReadingKey(string DeviceId, string Metric, DateTimeOffset Timestamp, int Seq);
