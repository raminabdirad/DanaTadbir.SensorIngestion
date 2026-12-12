namespace DT.SensorIngestion.Api;

public static class ConfigLoader
{
    const string FileName = "configRegistry.json";
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static ConfigModel Load()
    {
        // Next to the exe (AppContext.BaseDirectory), not the process current directory.
        var path = Path.Combine(AppContext.BaseDirectory, FileName);
        var config = JsonSerializer.Deserialize<ConfigModel>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidOperationException($"'{path}' is empty.");

        RequireAbsolute(config.Database.FilePath, "database.filePath");
        RequireText(config.Processing.ReadingsFolder, "processing.readingsFolder");
        RequireText(config.Processing.RulesFolder, "processing.rulesFolder");
        return config;
    }

    static void RequireText(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"{name} must not be empty.");
    }

    static void RequireAbsolute(string path, string name)
    {
        if (!Path.IsPathFullyQualified(path))
            throw new InvalidOperationException($"{name} must be an absolute path, but is '{path}'.");
    }
}
