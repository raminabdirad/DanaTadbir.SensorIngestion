namespace DT.SensorIngestion.Presentation.Common;

public sealed class DatabaseConfigModel
{
    public required string FilePath { get; init; }

    /// <summary>
    /// File that marks the repository root. A relative <see cref="FilePath"/> is resolved from the
    /// folder that contains it, so the CLI and the API use the same database however they are started.
    /// </summary>
    public required string RootMarker { get; init; }

    public string ResolvePath(string? overridePath = null)
    {
        if (!string.IsNullOrWhiteSpace(overridePath))
            return overridePath;

        if (Path.IsPathRooted(FilePath))
            return FilePath;

        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, RootMarker)))
                return Path.Combine(dir.FullName, FilePath);
        }

        return FilePath;
    }
}
