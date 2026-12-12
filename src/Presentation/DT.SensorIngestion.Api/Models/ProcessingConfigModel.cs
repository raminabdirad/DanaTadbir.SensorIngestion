namespace DT.SensorIngestion.Api.Models;

public sealed class ProcessingConfigModel
{
    public required string ReadingsFolder { get; init; }

    public required string RulesFolder { get; init; }

    public required bool RunOnStartup { get; init; }

    public required int AlertCooldownMinutes { get; init; }

    public required int RejectedLineMaxLength { get; init; }

    public required string TimestampFormat { get; init; }

    public TimeSpan AlertCooldown => TimeSpan.FromMinutes(AlertCooldownMinutes);

    // Folder names in configRegistry.json are relative to the application root:
    // AppContext.BaseDirectory (the running exe folder), not the process current directory.
    public string ReadingsFolderPath => Path.GetFullPath(ReadingsFolder, AppContext.BaseDirectory);

    public string RulesFolderPath => Path.GetFullPath(RulesFolder, AppContext.BaseDirectory);
}
