namespace DT.SensorIngestion.Presentation.Common;

public sealed class CliConfigModel
{
    public required string ProcessCommand { get; init; }

    public required string FlagPrefix { get; init; }

    public required string ReadingsFlag { get; init; }

    public required string RulesFlag { get; init; }

    public required string DatabaseFlag { get; init; }

    /// <summary>Readings file used when the readings flag is not given, relative to the application folder.</summary>
    public required string DefaultReadingsPath { get; init; }

    /// <summary>Rules file used when the rules flag is not given, relative to the application folder.</summary>
    public required string DefaultRulesPath { get; init; }
}
