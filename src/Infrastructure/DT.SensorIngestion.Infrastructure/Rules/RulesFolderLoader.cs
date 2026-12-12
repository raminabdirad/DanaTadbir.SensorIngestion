using System;
using System.Collections.Generic;

namespace DT.SensorIngestion.Infrastructure.Rules;

public static class RulesFolderLoader
{
    public const string FilePattern = "*.json";

    // I merge the rules of all files into one list. The same rule id in two files is an error that names both files.
    // I don't let one file quietly override another, because then the result would depend on which file name sorts last.
    public static IList<RuleEntity> Load(string folder)
    {
        var rules = new List<RuleEntity>();
        var fileOfRule = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var file in InputFolderHelper.FindFiles(folder, FilePattern, "rules"))
        {
            foreach (var rule in RulesFileLoader.Load(file))
            {
                if (fileOfRule.TryGetValue(rule.Id, out var firstFile))
                {
                    throw new InvalidOperationException(
                        $"Rule id '{rule.Id}' is defined in both '{firstFile}' and '{file}'.");
                }

                fileOfRule[rule.Id] = file;
                rules.Add(rule);
            }
        }

        return rules;
    }
}
