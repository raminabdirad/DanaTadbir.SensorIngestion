using DT.SensorIngestion.Presentation.Common;

namespace DT.SensorIngestion.Cli.Process;

internal sealed class ProcessCommandOptions
{
    private readonly Dictionary<string, string> _values;
    private readonly CliSettings _settings;

    private ProcessCommandOptions(Dictionary<string, string> values, CliSettings settings)
    {
        _values = values;
        _settings = settings;
    }

    public static ProcessCommandOptions Parse(string[] args, CliSettings settings)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < args.Length; i += 2) // args are in pairs, so we need to iterate by 2.
        {
            var name = args[i];
            if (!name.StartsWith(settings.FlagPrefix, StringComparison.Ordinal))
                throw new InvalidOperationException(string.Format(settings.UnexpectedArgumentMessage, name));

            if (i + 1 == args.Length)
                throw new InvalidOperationException(string.Format(settings.MissingValueMessage, name));

            values[name[settings.FlagPrefix.Length..]] = args[i + 1];
        }

        return new ProcessCommandOptions(values, settings);
    }

    public string Require(string name) =>
        _values.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException(string.Format(_settings.FlagRequiredMessage, _settings.FlagPrefix + name));

    public string? Optional(string name) =>
        _values.TryGetValue(name, out var value) ? value : null;
}
