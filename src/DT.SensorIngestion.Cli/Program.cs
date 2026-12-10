using DT.SensorIngestion.Application;
using DT.SensorIngestion.Domain;
using DT.SensorIngestion.Infrastructure;

try
{
    if (args.Length == 0)
        return 1;

    var flags = ParseFlags(args.Skip(1).ToArray());
    return args[0] switch
    {
        "process" => Process(flags),
        _ => Unknown(args[0])
    };
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static int Process(Dictionary<string, string> flags)
{
    var readingsPath = Require(flags, "readings");
    var rulesPath = Require(flags, "rules");
    var databasePath = Optional(flags, "db") ?? "sensor.db";
    var lines = File.ReadAllLines(readingsPath);
    var rules = RulesFileLoader.Load(rulesPath);

    using var store = new SqliteStore(databasePath);
    var outcome = new ProcessReadingsUseCase(store, OperatorSet.Create()).Execute(lines, rules);
    foreach (var line in outcome.LogLines)
        Console.WriteLine(line);
    Console.WriteLine(outcome.Report.Format());
    return 0;
}

static int Unknown(string command)
{
    Console.Error.WriteLine($"Unknown command '{command}'.");
    PrintUsage();
    return 1;
}

static Dictionary<string, string> ParseFlags(string[] args)
{
    var flags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < args.Length; i++)
    {
        if (!args[i].StartsWith("--", StringComparison.Ordinal))
            throw new InvalidOperationException($"Unexpected argument '{args[i]}'.");

        var key = args[i][2..];
        if (i + 1 >= args.Length)
            throw new InvalidOperationException($"Missing value for --{key}.");

        flags[key] = args[++i];
    }

    return flags;
}

static string Require(Dictionary<string, string> flags, string name) =>
    flags.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)
        ? value
        : throw new InvalidOperationException($"--{name} is required.");

static string? Optional(Dictionary<string, string> flags, string name) =>
    flags.TryGetValue(name, out var value) ? value : null;

static void PrintUsage()
{
    Console.WriteLine(
        """
        Please use the command as follows:

        process [--readings <readings.jsonl>] [--rules <rules.json>] [--db <sensor.db>]

        --readings : The path to the readings file.
        --rules : The path to the rules file.
        --db : The path to the database file (Optional, default is sensor.db)
        """);
}
