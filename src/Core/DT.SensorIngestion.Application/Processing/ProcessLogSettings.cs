namespace DT.SensorIngestion.Application;

public sealed record ProcessLogSettings(
    int RejectedLineMaxLength,
    string TimestampFormat,
    string RejectedLog,
    string EpisodeLog,
    string AlertLog);
