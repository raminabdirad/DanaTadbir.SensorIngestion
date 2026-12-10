namespace DT.SensorIngestion.Presentation.Common;

public sealed class ProcessingConfigModel
{
    public required int AlertCooldownMinutes { get; init; }

    public required int RejectedLineMaxLength { get; init; }

    public required string TimestampFormat { get; init; }

    public TimeSpan AlertCooldown => TimeSpan.FromMinutes(AlertCooldownMinutes);
}
