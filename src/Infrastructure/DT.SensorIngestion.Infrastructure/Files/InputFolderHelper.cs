namespace DT.SensorIngestion.Infrastructure.Files;

public static class InputFolderHelper
{
    public static IList<string> FindFiles(string folder, string pattern, string kind)
    {
        if (!Directory.Exists(folder))
            throw new InvalidOperationException($"The {kind} folder '{folder}' does not exist.");

        var files = Directory.GetFiles(folder, pattern, SearchOption.TopDirectoryOnly);
        if (files.Length == 0)
            throw new InvalidOperationException($"The {kind} folder '{folder}' has no {pattern} files.");

        Array.Sort(files, StringComparer.Ordinal);
        return files;
    }
}
