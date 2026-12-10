namespace DT.SensorIngestion.Presentation.Common.DependencyInjection;

public static class SensorIngestionServiceCollectionExtensions
{
    public static IServiceCollection AddSensorIngestion(this IServiceCollection services, ConfigModel config)
    {
        // I put everything both hosts share in this one method so the CLI and the API are wired the same way.
        // The aggregator and operators have no state, so one shared instance is enough. The repo owns a connection, so I
        // make it scoped (one per request, or one per CLI run) and let the container dispose it.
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
