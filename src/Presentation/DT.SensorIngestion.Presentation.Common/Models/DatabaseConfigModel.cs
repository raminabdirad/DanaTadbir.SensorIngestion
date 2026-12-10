namespace DT.SensorIngestion.Presentation.Common;

public sealed class DatabaseConfigModel
{
    /// <summary>Absolute path of the SQLite database file, shared by the CLI and the API.</summary>
    public required string FilePath { get; init; }
}
