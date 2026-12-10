using System.Globalization;
using System.Text.Json;
using DT.SensorIngestion.Application;
using DT.SensorIngestion.Domain;
using DT.SensorIngestion.Infrastructure;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    PrintUsage();
    return args.Length == 0 ? 1 : 0;
}

try
{
    var flags = ParseFlags(args.Skip(1).ToArray());
    return args[0] switch
    {
        "process" => Process(flags),
        "aggregate" => Aggregate(flags),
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

static int Aggregate(Dictionary<string, string> flags)
{
    var databasePath = Optional(flags, "db") ?? "sensor.db";
    var deviceId = Require(flags, "device");
    var metric = Require(flags, "metric");
    var from = ParseTimestamp(Require(flags, "from"));
    var to = ParseTimestamp(Require(flags, "to"));
    if (!int.TryParse(Require(flags, "bucket-seconds"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var bucketSeconds))
        throw new InvalidOperationException("bucket-seconds must be an integer.");

    using var store = new SqliteStore(databasePath);
    var buckets = new AggregateReadingsUseCase(store).Execute(deviceId, metric, from, to, bucketSeconds);
    Console.WriteLine(JsonSerializer.Serialize(buckets, new JsonSerializerOptions { WriteIndented = true }));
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

static DateTimeOffset ParseTimestamp(string text)
{
    if (!ReadingParser.TryParseUtc(text, out var timestamp))
        throw new InvalidOperationException($"'{text}' is not an explicit UTC timestamp.");

    return timestamp;
}

static void PrintUsage()
{
    Console.WriteLine(
        """
        DT.SensorIngestion.Cli

        process --readings <readings.jsonl> --rules <rules.json> [--db <sensor.db>]
        aggregate --device <id> --metric <name> --from <utc> --to <utc> --bucket-seconds <n> [--db <sensor.db>]
        """);
}
