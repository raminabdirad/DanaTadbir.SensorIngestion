namespace DT.SensorIngestion.Application.Processing;

public sealed record ProcessLogConfig(int RejectedLineMaxLength, string TimestampFormat);