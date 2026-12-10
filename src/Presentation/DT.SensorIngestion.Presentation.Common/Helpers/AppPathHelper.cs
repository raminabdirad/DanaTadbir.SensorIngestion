namespace DT.SensorIngestion.Presentation.Common;

public static class AppPathHelper
{
    /// <summary>
    /// Returns the path the caller asked for when one is given. Otherwise returns the default path,
    /// resolved against the application folder (an absolute default is kept as it is).
    /// </summary>
    public static string Resolve(string defaultPath, string? requestedPath = null) =>
        string.IsNullOrWhiteSpace(requestedPath)
            ? Path.GetFullPath(defaultPath, AppContext.BaseDirectory)
            : requestedPath;
}
