using System;
using System.IO;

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

    // I read the config from next to the exe (AppContext.BaseDirectory), not the current folder,
    // so the API finds it from anywhere.
    // The database path must be absolute, so it can't change with the way the app is started. If it were relative,
    // starting the API from another folder could create a second, empty database.
    // The readings and rules folders are the opposite on purpose. They are relative to the application root,
    // and ProcessingConfigModel turns them into full paths. So here I only check that they are not empty.
    public static ConfigModel Load()
    {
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