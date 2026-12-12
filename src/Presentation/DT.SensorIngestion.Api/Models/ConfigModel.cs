namespace DT.SensorIngestion.Api;

public sealed class ConfigModel
{
    public required DatabaseConfigModel Database { get; init; }

    public required ProcessingConfigModel Processing { get; init; }

    public required ApiConfigModel Api { get; init; }
}
