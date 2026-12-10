using System.Text.Json;

namespace DT.SensorIngestion.Presentation.Common;

public sealed class ConfigModel
{
    private const string FileName = "configRegistry.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public required DatabaseConfigModel Database { get; init; }

    public required CliConfigModel Cli { get; init; }

    public required ProcessingConfigModel Processing { get; init; }

    public required ApiConfigModel Api { get; init; }

    public static ConfigModel Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, FileName);
        return JsonSerializer.Deserialize<ConfigModel>(File.ReadAllText(path), Options)
            ?? throw new InvalidOperationException($"'{path}' is empty.");
    }
}