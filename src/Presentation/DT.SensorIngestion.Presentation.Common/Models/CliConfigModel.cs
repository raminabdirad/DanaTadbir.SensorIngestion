namespace DT.SensorIngestion.Presentation.Common;

public sealed class CliConfigModel
{
    public required string ProcessCommand { get; init; }

    public required string FlagPrefix { get; init; }

    public required string ReadingsFlag { get; init; }

    public required string RulesFlag { get; init; }

    public required string DatabaseFlag { get; init; }
}
