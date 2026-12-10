namespace DT.SensorIngestion.Presentation.Common;

public sealed class DatabaseConfigModel
{
    /// <summary>Default database file, relative to the application folder.</summary>
    public required string FilePath { get; init; }
}
