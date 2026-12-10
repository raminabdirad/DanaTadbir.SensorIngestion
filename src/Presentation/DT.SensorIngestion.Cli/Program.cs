try
{
    return Run(ConfigLoader.Load());
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static int Run(ConfigModel cfg)
{
    var cfgProcessing = cfg.Processing;
    var rules = RulesFileLoader.Load(cfgProcessing.RulesPath);

    var services = new ServiceCollection();
    services.AddSensorIngestion(cfg);
    services.AddSingleton<IProcessLogger, ConsoleProcessLogger>();
    services.AddScoped<ProcessReadingsUseCase>();

    using var provider = services.BuildServiceProvider();
    using var scope = provider.CreateScope();
    var report = scope.ServiceProvider.GetRequiredService<ProcessReadingsUseCase>().Execute(
        new FileReadingSource(cfgProcessing.ReadingsPath),
        rules,
        cfgProcessing.AlertCooldown,
        new(cfgProcessing.RejectedLineMaxLength, cfgProcessing.TimestampFormat));
    Console.WriteLine(ProcessReportFormatHelper.Format(report));
    return 0;
}