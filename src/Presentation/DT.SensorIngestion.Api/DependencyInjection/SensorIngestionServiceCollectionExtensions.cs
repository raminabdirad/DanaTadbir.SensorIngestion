using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DT.SensorIngestion.Api.DependencyInjection;

public static class SensorIngestionServiceCollectionExtensions
{
    // name says what gets registered: the sqlite repo, the operators, the aggregator, and the three use cases
    public static IServiceCollection AddRepoOperatorsAndUseCases(this IServiceCollection services, ConfigModel config)
    {
        // Everything the host needs from the core is registered here, in one place.
        // The aggregator and operators have no state, so one shared instance is fine.
        // The repo holds a connection, so I made it scoped (one per request, or one per processing run)
        // and the container disposes it for me.
        services.AddSingleton(config);
        services.AddSingleton<IAggregator, TimeBucketAggregator>();
        foreach (var op in OperatorRegistry.GetAll())
            services.AddSingleton(op);

        services.AddScoped<ISensorRepo>(provider =>
        {
            // "Database:FilePath" is host configuration (environment, command line, or test host). It overrides configRegistry.json.
            var configured = provider.GetService<IConfiguration>()?["Database:FilePath"];
            var path = string.IsNullOrWhiteSpace(configured) ? config.Database.FilePath : configured;
            return new SqliteRepo(path);
        });

        // The host still has to register an IProcessLogger. Where the log lines go is its decision.
        services.AddScoped<ProcessReadingsUseCase>();
        services.AddScoped<AggregateReadingsUseCase>();
        services.AddScoped<ReadAlertsUseCase>();
        return services;
    }
}
