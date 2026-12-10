using DT.SensorIngestion.Application.Processing;
using DT.SensorIngestion.Domain.Operators;
using DT.SensorIngestion.Infrastructure.Repo;
using DT.SensorIngestion.Infrastructure.Rules;
using DT.SensorIngestion.Presentation.Common;

try
{
    if (args.Length > 0)
        throw new ArgumentException($"Unexpected argument '{args[0]}'. All paths are set in configRegistry.json.");

    return Run(ConfigLoader.Load());
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static int Run(ConfigModel cfg)
{
    var processing = cfg.Processing;
    var lines = File.ReadAllLines(processing.ReadingsPath);
    var rules = RulesFileLoader.Load(processing.RulesPath);

    using var repo = new SqliteRepo(cfg.Database.FilePath);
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
