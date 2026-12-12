namespace DT.SensorIngestion.Infrastructure.Readings;

public sealed class FolderReadingSource : IReadingSource
{
    public const string FilePattern = "*.jsonl";

    private readonly string _folder;

    public FolderReadingSource(string folder)
    {
        _folder = folder;
    }

    public IList<string> ReadLines()
    {
        var lines = new List<string>();
        foreach (var file in InputFolderHelper.FindFiles(_folder, FilePattern, "readings"))
            lines.AddRange(File.ReadAllLines(file));

        return lines;
    }
}
