using DT.SensorIngestion.Application;
using DT.SensorIngestion.Application.Processing;
using DT.SensorIngestion.Cli;
using DT.SensorIngestion.Cli.Process;
using DT.SensorIngestion.Domain;
using DT.SensorIngestion.Domain.Operators;
using DT.SensorIngestion.Infrastructure;
using DT.SensorIngestion.Infrastructure.Rules;
using DT.SensorIngestion.Infrastructure.Storage;
using DT.SensorIngestion.Presentation.Common;

try
{
    var settings = AppSettings.Load();

    if (args.Length == 0)
        return 1;

    if (args[0] != settings.Cli.ProcessCommand)
        return Unknown(settings.Cli);

    var options = ProcessCommandOptions.Parse(args.Skip(1).ToArray(), settings.Cli);
    return Process(options, settings);
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static int Process(ProcessCommandOptions options, AppSettings settings)
{
    var cli = settings.Cli;
    var readingsPath = options.Require(cli.ReadingsFlag);
    var rulesPath = options.Require(cli.RulesFlag);
    var databasePath = settings.Database.ResolvePath(options.Optional(cli.DatabaseFlag));
    var lines = File.ReadAllLines(readingsPath);
    var rules = RulesFileLoader.Load(rulesPath);

    using var store = new SqliteStore(databasePath);
    var processing = settings.Processing;
    var outcome = new ProcessReadingsUseCase(store, OperatorFactory.Create()).Execute(
        lines,
        rules,
        processing.AlertCooldown,
        new ProcessLogSettings(processing.RejectedLineMaxLength, processing.TimestampFormat));
    foreach (var line in outcome.LogLines)
        Console.WriteLine(line);
    Console.WriteLine(processing.FormatReport(outcome.Report));
    return 0;
}

static int Unknown(CliSettings cli)
{
    var flag = cli.FlagPrefix;
    Console.WriteLine(string.Join(
        Environment.NewLine,
        "Please use the command as::",
        "",
        $"{cli.ProcessCommand} [{flag}{cli.ReadingsFlag} <readings.jsonl>] [{flag}{cli.RulesFlag} <rules.json>] [{flag}{cli.DatabaseFlag} <sensor.db>]",
        "",
        $"{flag}{cli.ReadingsFlag} : The path to the readings file.",
        $"{flag}{cli.RulesFlag} : The path to the rules file.",
        $"{flag}{cli.DatabaseFlag} : The path to the database file (Optional, default comes from configRegistry.json)"));
    return 1;
}
