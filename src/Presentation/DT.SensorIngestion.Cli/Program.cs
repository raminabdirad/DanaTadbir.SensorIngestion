using DT.SensorIngestion.Application.Processing;
using DT.SensorIngestion.Cli.Process;
using DT.SensorIngestion.Domain.Operators;
using DT.SensorIngestion.Infrastructure.Repo;
using DT.SensorIngestion.Infrastructure.Rules;
using DT.SensorIngestion.Presentation.Common;

try
{
    var cfg = ConfigLoader.Load();

    if (args.Length == 0)
        return 1;

    if (args[0] != cfg.Cli.ProcessCommand)
        return UnknownArg(cfg);

    var options = ProcessCommandOptions.Parse(args.Skip(1).ToArray(), cfg.Cli);
    return Process(options, cfg);
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static int Process(ProcessCommandOptions options, ConfigModel cfg)
{
    var cli = cfg.Cli;
    var readingsPath = AppPathHelper.Resolve(cli.DefaultReadingsPath, options.Optional(cli.ReadingsFlag));
    var rulesPath = AppPathHelper.Resolve(cli.DefaultRulesPath, options.Optional(cli.RulesFlag));
    var databasePath = AppPathHelper.Resolve(cfg.Database.FilePath, options.Optional(cli.DatabaseFlag));
    var lines = File.ReadAllLines(readingsPath);
    var rules = RulesFileLoader.Load(rulesPath);

    using var repo = new SqliteRepo(databasePath);
    var processing = cfg.Processing;
    var outcome = new ProcessReadingsUseCase(repo, OperatorFactory.Create()).Execute(
        lines,
        rules,
        processing.AlertCooldown,
        new ProcessLogSettings(processing.RejectedLineMaxLength, processing.TimestampFormat));
    foreach (var line in outcome.LogLines)
        Console.WriteLine(line);
    Console.WriteLine(ProcessReportFormatHelper.Format(outcome.Report));
    return 0;
}

static int UnknownArg(ConfigModel cfg)
{
    var cli = cfg.Cli;
    var flag = cli.FlagPrefix;
    Console.WriteLine(string.Join(
        Environment.NewLine,
        "Please use the command as::",
        "",
        $"{cli.ProcessCommand} [{flag}{cli.ReadingsFlag} <readings.jsonl>] [{flag}{cli.RulesFlag} <rules.json>] [{flag}{cli.DatabaseFlag} <sensor.db>]",
        "",
        $"{flag}{cli.ReadingsFlag} : The path to the readings file (Optional, default: {cli.DefaultReadingsPath} in the application folder).",
        $"{flag}{cli.RulesFlag} : The path to the rules file (Optional, default: {cli.DefaultRulesPath} in the application folder).",
        $"{flag}{cli.DatabaseFlag} : The path to the database file (Optional, default: {cfg.Database.FilePath} in the application folder)."));
    return 1;
}