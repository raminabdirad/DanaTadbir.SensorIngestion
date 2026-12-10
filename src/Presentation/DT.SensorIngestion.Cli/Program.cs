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

    var services = new ServiceCollection();
    services.AddSensorIngestion(cfg);
    services.AddSingleton<IProcessLogger, ConsoleProcessLogger>();
    services.AddScoped<ProcessReadingsUseCase>();

    using var provider = services.BuildServiceProvider();
    using var scope = provider.CreateScope();
    var report = scope.ServiceProvider.GetRequiredService<ProcessReadingsUseCase>().Execute(
        new FileReadingSource(processing.ReadingsPath),
        rules,
        processing.AlertCooldown,
        new ProcessLogSettings(processing.RejectedLineMaxLength, processing.TimestampFormat));
    Console.WriteLine(ProcessReportFormatHelper.Format(report));
    return 0;
}
