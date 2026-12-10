namespace DT.SensorIngestion.Application.Processing;

public sealed record ProcessLogSettings(int RejectedLineMaxLength, string TimestampFormat);
