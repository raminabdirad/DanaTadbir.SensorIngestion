using System;
using System.IO;
using System.Linq;
using Xunit;

namespace DT.SensorIngestion.Tests.Processing;

public class InputFolderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"sensor-input-{Guid.NewGuid():N}");

    public InputFolderTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Readings_from_all_jsonl_files_are_read_in_file_name_order_and_other_files_are_ignored()
    {
        File.WriteAllLines(Path.Combine(_root, "b.jsonl"), ["b1", "b2"]);
        File.WriteAllLines(Path.Combine(_root, "a.jsonl"), ["a1"]);
        File.WriteAllText(Path.Combine(_root, ".gitkeep"), "");
        File.WriteAllText(Path.Combine(_root, "notes.txt"), "not a reading");

        var lines = new FolderReadingSource(_root).ReadLines();

        Assert.Equal(["a1", "b1", "b2"], lines);
    }

    [Fact]
    public void A_missing_or_empty_readings_folder_is_an_error_that_names_the_folder()
    {
        var missing = Path.Combine(_root, "nope");
        var missingError = Assert.Throws<InvalidOperationException>(() => new FolderReadingSource(missing).ReadLines());
        Assert.Contains("does not exist", missingError.Message);
        Assert.Contains(missing, missingError.Message);

        var emptyError = Assert.Throws<InvalidOperationException>(() => new FolderReadingSource(_root).ReadLines());
        Assert.Contains("no *.jsonl files", emptyError.Message);
    }

    [Fact]
    public void Rules_from_all_json_files_are_merged()
    {
        File.WriteAllText(Path.Combine(_root, "one.json"), Rule("r1"));
        File.WriteAllText(Path.Combine(_root, "two.json"), Rule("r2"));

        var rules = RulesFolderLoader.Load(_root);

        Assert.Equal(["r1", "r2"], rules.Select(r => r.Id));
    }

    [Fact]
    public void The_same_rule_id_in_two_files_is_an_error_that_names_both_files()
    {
        File.WriteAllText(Path.Combine(_root, "one.json"), Rule("same"));
        File.WriteAllText(Path.Combine(_root, "two.json"), Rule("same"));

        var error = Assert.Throws<InvalidOperationException>(() => RulesFolderLoader.Load(_root));

        Assert.Contains("'same'", error.Message);
        Assert.Contains("one.json", error.Message);
        Assert.Contains("two.json", error.Message);
    }

    private static string Rule(string id) =>
        $$"""[{ "id": "{{id}}", "name": "{{id}}", "metric": "temperature", "operator": "GreaterThan", "threshold": 80, "enabled": true }]""";
}
