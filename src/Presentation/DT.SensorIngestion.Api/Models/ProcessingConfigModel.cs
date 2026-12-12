using System;
using System.IO;

namespace DT.SensorIngestion.Api;

public sealed class ProcessingConfigModel
{
    /// <summary>Folder with the readings files (*.jsonl), as written in configRegistry.json. Use <see cref="ReadingsFolderPath"/> to read it.</summary>
    public required string ReadingsFolder { get; init; }

    /// <summary>Folder with the rules files (*.json), as written in configRegistry.json. Use <see cref="RulesFolderPath"/> to read it.</summary>
    public required string RulesFolder { get; init; }

    /// <summary>When true, the API processes the two folders once while it starts.</summary>
    public required bool RunOnStartup { get; init; }

    public required int AlertCooldownMinutes { get; init; }

    public required int RejectedLineMaxLength { get; init; }

    public required string TimestampFormat { get; init; }

    public TimeSpan AlertCooldown => TimeSpan.FromMinutes(AlertCooldownMinutes);

    // The folder names in configRegistry.json are relative to the application root. I define the application root as the
    // folder of the running exe (AppContext.BaseDirectory), the same place configRegistry.json itself is read from.
    // I did not use the current directory, because it changes depending on how the app is started.
    // The project file copies data/Readings and data/Rules from the solution into "readings" and "rules" next to the exe,
    // so the source of truth stays in the solution's data folder. An absolute path in the config is also accepted as it is.
    public string ReadingsFolderPath => Path.GetFullPath(ReadingsFolder, AppContext.BaseDirectory);

    public string RulesFolderPath => Path.GetFullPath(RulesFolder, AppContext.BaseDirectory);
}
