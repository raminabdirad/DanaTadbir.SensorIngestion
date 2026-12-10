using DT.SensorIngestion.Presentation.Common;

namespace DT.SensorIngestion.Cli.Process;

internal sealed class ProcessCommandOptions
{
    private readonly Dictionary<string, string> _values;
    private readonly CliConfigModel _settings;

    private ProcessCommandOptions(Dictionary<string, string> values, CliConfigModel settings)
    {
        _values = values;
        _settings = settings;
    }

    public static ProcessCommandOptions Parse(string[] args, CliConfigModel settings)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < args.Length; i += 2) // args are in pairs, so we need to iterate by 2.
        {
            var name = args[i];
            if (!name.StartsWith(settings.FlagPrefix, StringComparison.Ordinal))
                throw new InvalidOperationException($"Unexpected argument '{name}'.");

            if (i + 1 == args.Length)
                throw new InvalidOperationException($"Missing value for {name}.");

            values[name[settings.FlagPrefix.Length..]] = args[i + 1];
        }

        return new ProcessCommandOptions(values, settings);
    }

    public string Require(string name) =>
        _values.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException($"{_settings.FlagPrefix}{name} is required.");

    public string? Optional(string name) =>
        _values.TryGetValue(name, out var value) ? value : null;
}
