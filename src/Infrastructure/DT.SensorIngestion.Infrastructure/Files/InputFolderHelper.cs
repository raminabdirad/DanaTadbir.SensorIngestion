using System;
using System.Collections.Generic;
using System.IO;

namespace DT.SensorIngestion.Infrastructure.Files;

public static class InputFolderHelper
{
    // I give back the files in a fixed order (sorted by name, ordinal). The folder can hold many files and
    // dedup is first-wins, so an unstable order would make the result change between runs or machines.
    // I only look at the top folder and only at the pattern I was given, so a .gitkeep or an editor temp file is never read as data.
    // An empty folder is an error, not "nothing to do". With no rules, every reading would pass and nobody would notice.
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
