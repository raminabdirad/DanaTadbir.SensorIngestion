using System.Text.Json;

namespace DT.SensorIngestion.Presentation.Common;

public static class ConfigLoader
{
    private const string FileName = "configRegistry.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static ConfigModel Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, FileName);
        return JsonSerializer.Deserialize<ConfigModel>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidOperationException($"'{path}' is empty.");
    }
}
