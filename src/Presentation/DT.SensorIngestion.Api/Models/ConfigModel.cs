namespace DT.SensorIngestion.Api.Models;

public sealed class ConfigModel
{
    public required DatabaseConfigModel Database { get; init; }

    public required ProcessingConfigModel Processing { get; init; }

    public required ApiConfigModel Api { get; init; }
}
