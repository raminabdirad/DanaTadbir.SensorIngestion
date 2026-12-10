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
        var config = JsonSerializer.Deserialize<ConfigModel>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidOperationException($"'{path}' is empty.");

        RequireAbsolute(config.Database.FilePath, "database.filePath");
        RequireAbsolute(config.Processing.ReadingsPath, "processing.readingsPath");
        RequireAbsolute(config.Processing.RulesPath, "processing.rulesPath");
        return config;
    }

    private static void RequireAbsolute(string path, string name)
    {
        if (!Path.IsPathFullyQualified(path))
            throw new InvalidOperationException($"{name} must be an absolute path, but is '{path}'.");
    }
}
