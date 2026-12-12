namespace DT.SensorIngestion.Api;

public static class ConfigLoader
{
    const string FileName = "configRegistry.json";
    const string ApiProjectFile = "DT.SensorIngestion.Api.csproj";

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

        return new ConfigModel
        {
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

        // Relative paths are against the Api project folder (the folder that contains the .csproj).
        // When that project file is not nearby (published layout), fall back to the exe folder.
        return Path.GetFullPath(configured, FindApiProjectDirectory());
    }

    static string FindApiProjectDirectory()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, ApiProjectFile)))
                return dir.FullName;
        }

        return AppContext.BaseDirectory;
    }

    static void RequireText(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"{name} must not be empty.");
    }
}
