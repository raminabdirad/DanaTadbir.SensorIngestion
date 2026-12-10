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

    // I read the config next to the executable (AppContext.BaseDirectory), not from the current directory, so the CLI and
    // the API find it wherever they are started from.
    // I require absolute paths because the CLI and the API must open the same database file. A relative path would
    // resolve differently for each host and give each of them its own file.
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