using DT.SensorIngestion.Application;
using DT.SensorIngestion.Cli;
using DT.SensorIngestion.Domain;
using DT.SensorIngestion.Infrastructure;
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
    var outcome = new ProcessReadingsUseCase(store, OperatorSet.Create()).Execute(lines, rules);
    foreach (var line in outcome.LogLines)
        Console.WriteLine(line);
    Console.WriteLine(outcome.Report.Format());
    return 0;
}

static int Unknown(CliSettings cli)
{
    Console.WriteLine(string.Join(Environment.NewLine, cli.Usage));
    return 1;
}
