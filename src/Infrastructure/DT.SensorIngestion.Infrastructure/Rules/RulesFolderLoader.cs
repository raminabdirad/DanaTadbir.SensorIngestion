namespace DT.SensorIngestion.Infrastructure.Rules;

public static class RulesFolderLoader
{
    public const string FilePattern = "*.json";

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
