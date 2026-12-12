using DT.SensorIngestion.Api.Models;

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

        RequireText(config.Processing.ReadingsFolder, "processing.readingsFolder");
        RequireText(config.Processing.RulesFolder, "processing.rulesFolder");

        return new() {
            Database = new DatabaseConfigModel { FilePath = ResolveDatabasePath(config.Database.FilePath) },
            Processing = config.Processing,
            Api = config.Api
        };
    }

    static string ResolveDatabasePath(string configured)
    {
        RequireText(configured, "database.filePath");
        if (Path.IsPathFullyQualified(configured))
            return Path.GetFullPath(configured);

        // Same base as readings/rules: the exe folder, where data/** is copied at build time.
        return Path.GetFullPath(configured, AppContext.BaseDirectory);
    }

    static void RequireText(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"{name} must not be empty.");
    }
}