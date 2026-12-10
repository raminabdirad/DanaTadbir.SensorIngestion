using DT.SensorIngestion.Application.Processing;
using DT.SensorIngestion.Cli;
using DT.SensorIngestion.Domain.Operators;
using DT.SensorIngestion.Infrastructure.Readings;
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
    var rules = RulesFileLoader.Load(processing.RulesPath);

    using var repo = new SqliteRepo(cfg.Database.FilePath);
    var report = new ProcessReadingsUseCase(repo, OperatorFactory.Create(), new ConsoleProcessLogger()).Execute(
        new FileReadingSource(processing.ReadingsPath),
        rules,
        processing.AlertCooldown,
        new ProcessLogSettings(processing.RejectedLineMaxLength, processing.TimestampFormat));
    Console.WriteLine(ProcessReportFormatHelper.Format(report));
    return 0;
}
