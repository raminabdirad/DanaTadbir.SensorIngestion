using System.Collections.Generic;
using System.IO;

namespace DT.SensorIngestion.Infrastructure.Readings;

/// <summary>Reads every .jsonl file in a folder, in file name order, as one long list of lines.</summary>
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
        // I join all files into one stream, so dedup and the report counters work across files, not per file.
        var lines = new List<string>();
        foreach (var file in InputFolderHelper.FindFiles(_folder, FilePattern, "readings"))
            lines.AddRange(File.ReadAllLines(file));

        return lines;
    }
}