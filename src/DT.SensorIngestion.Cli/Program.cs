using DT.SensorIngestion.Application;
using DT.SensorIngestion.Cli;
using DT.SensorIngestion.Domain;
using DT.SensorIngestion.Infrastructure;

try
{
    if (args.Length == 0)
        return 1;

    if (args[0] != "process")
        return Unknown(args[0]);

    var options = ProcessCommandOptions.Parse(args.Skip(1).ToArray());
    return Process(options);
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static int Process(ProcessCommandOptions options)
{
    var readingsPath = options.Require("readings");
    var rulesPath = options.Require("rules");
    var databasePath = options.Optional("db") ?? "sensor.db";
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
    Console.WriteLine(
        """
        Please use the command as::

        process [--readings <readings.jsonl>] [--rules <rules.json>] [--db <sensor.db>]

        --readings : The path to the readings file.
        --rules : The path to the rules file.
        --db : The path to the database file (Optional, default is sensor.db)
        """);
    return 1;
}

