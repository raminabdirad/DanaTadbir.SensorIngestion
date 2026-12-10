namespace DT.SensorIngestion.Presentation.Common;

public sealed class CliSettings
{
    public required string ProcessCommand { get; init; }

    public required string FlagPrefix { get; init; }

    public required string ReadingsFlag { get; init; }

    public required string RulesFlag { get; init; }

    public required string DatabaseFlag { get; init; }

    public required string UnexpectedArgumentMessage { get; init; }

    public required string MissingValueMessage { get; init; }

    public required string FlagRequiredMessage { get; init; }

    public required string[] Usage { get; init; }
}
