namespace DT.SensorIngestion.Presentation.Common;

public sealed class DatabaseConfigModel
{
    public required string FilePath { get; init; }

    /// <summary>
    /// File that marks the repository root. See <see cref="DatabasePathHelper"/> for how it is used.
    /// </summary>
    public required string RootMarker { get; init; }
}
