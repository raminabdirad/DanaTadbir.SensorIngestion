namespace DT.SensorIngestion.Presentation.Common;

public static class DatabasePathHelper
{
    /// <summary>
    /// Returns the database file to use. An explicit override wins, then an absolute configured path.
    /// A relative configured path is resolved from the folder that contains the root marker file, so
    /// the CLI and the API use the same database however they are started.
    /// </summary>
    public static string Resolve(DatabaseConfigModel database, string? overridePath = null)
    {
        if (!string.IsNullOrWhiteSpace(overridePath))
            return overridePath;

        if (Path.IsPathRooted(database.FilePath))
            return database.FilePath;

        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, database.RootMarker)))
                return Path.Combine(dir.FullName, database.FilePath);
        }

        return database.FilePath;
    }
}
