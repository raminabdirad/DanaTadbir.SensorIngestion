namespace DT.SensorIngestion.Presentation.Common.DependencyInjection;

public static class SensorIngestionServiceCollectionExtensions
{
    public static IServiceCollection AddSensorIngestion(this IServiceCollection services, ConfigModel config)
    {
        services.AddSingleton(config);
        services.AddSingleton<IAggregator, TimeBucketAggregator>();
        foreach (var op in OperatorFactory.Create())
            services.AddSingleton(op);

        services.AddScoped<ISensorRepo>(provider =>
        {
            // "Database:FilePath" is host configuration (environment, command line, or test host). It overrides configRegistry.json.
            var configured = provider.GetService<IConfiguration>()?["Database:FilePath"];
            var path = string.IsNullOrWhiteSpace(configured) ? config.Database.FilePath : configured;
            return new SqliteRepo(path);
        });

        services.AddScoped<AggregateReadingsUseCase>();
        services.AddScoped<ReadAlertsUseCase>();
        return services;
    }
}
