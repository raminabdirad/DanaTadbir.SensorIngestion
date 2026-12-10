namespace DT.SensorIngestion.Presentation.Common;

public sealed class ProcessingConfigModel
{
    /// <summary>Absolute path of the readings file the CLI processes.</summary>
    public required string ReadingsPath { get; init; }

    /// <summary>Absolute path of the rules file the CLI loads.</summary>
    public required string RulesPath { get; init; }

    public required int AlertCooldownMinutes { get; init; }

    public required int RejectedLineMaxLength { get; init; }

    public required string TimestampFormat { get; init; }

    public TimeSpan AlertCooldown => TimeSpan.FromMinutes(AlertCooldownMinutes);
}
