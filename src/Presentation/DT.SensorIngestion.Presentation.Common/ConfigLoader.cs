namespace DT.SensorIngestion.Presentation.Common;

public static class ConfigLoader
{
    const string FileName = "configRegistry.json";
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    // I read the config from next to the exe (AppContext.BaseDirectory), not the current folder,
    // so the CLI and the API find it from anywhere.
    // Paths must be absolute because both apps must open the same database file. A relative path
    // would point to a different place for each app, and we would get two databases.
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

    static void RequireAbsolute(string path, string name)
    {
        if (!Path.IsPathFullyQualified(path))
            throw new InvalidOperationException($"{name} must be an absolute path, but is '{path}'.");
    }
}