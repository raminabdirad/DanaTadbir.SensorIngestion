namespace DT.SensorIngestion.Cli;

internal sealed class ProcessCommandOptions
{
    private readonly Dictionary<string, string> _values;

    private ProcessCommandOptions(Dictionary<string, string> values)
    {
        _values = values;
    }

    public static ProcessCommandOptions Parse(string[] args)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < args.Length; i += 2) // args are in pairs, so we need to iterate by 2.
        {
            var name = args[i];
            if (!name.StartsWith("--"))
                throw new InvalidOperationException($"Unexpected argument '{name}'.");

            if (i + 1 == args.Length)
                throw new InvalidOperationException($"Missing value for {name}.");

            values[name[2..]] = args[i + 1]; // 2 is for two dashes.
        }

        return new ProcessCommandOptions(values);
    }

    public string Require(string name) =>
        _values.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException($"--{name} is required.");

    public string? Optional(string name) =>
        _values.TryGetValue(name, out var value) ? value : null;
}