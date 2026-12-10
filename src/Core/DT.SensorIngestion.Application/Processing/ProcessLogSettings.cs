namespace DT.SensorIngestion.Application.Processing;

public sealed record ProcessLogSettings(
    int RejectedLineMaxLength,
    string TimestampFormat,
    string RejectedLog,
    string EpisodeLog,
    string AlertLog);
