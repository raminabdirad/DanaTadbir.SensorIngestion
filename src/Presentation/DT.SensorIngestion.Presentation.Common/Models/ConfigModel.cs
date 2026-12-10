namespace DT.SensorIngestion.Presentation.Common;

/// <summary>Root of <c>configRegistry.json</c>. One property per top-level section.</summary>
public sealed class ConfigModel
{
    public required DatabaseConfigModel Database { get; init; }

    public required CliConfigModel Cli { get; init; }

    public required ProcessingConfigModel Processing { get; init; }

    public required ApiConfigModel Api { get; init; }
}
