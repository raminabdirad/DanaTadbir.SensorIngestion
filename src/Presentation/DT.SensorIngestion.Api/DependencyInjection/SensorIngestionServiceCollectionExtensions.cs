using DT.SensorIngestion.Api.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DT.SensorIngestion.Api.DependencyInjection;

public static class SensorIngestionServiceCollectionExtensions
{
    public static IServiceCollection AddRepoOperatorsAndUseCases(this IServiceCollection services, ConfigModel config)
    {
        services.AddSingleton(config);
        services.AddSingleton<IAggregator, TimeBucketAggregator>();
        foreach (var op in OperatorRegistry.GetAll())
            services.AddSingleton(op);

        services.AddScoped<ISensorRepo>(provider =>
        {
            // Host setting overrides configRegistry.json (used by API tests).
            var configured = provider.GetService<IConfiguration>()?["Database:FilePath"];
            var path = string.IsNullOrWhiteSpace(configured) ? config.Database.FilePath : configured;
            return new SqliteRepo(path);
        });

        services.AddScoped<ProcessReadingsUseCase>();
        services.AddScoped<AggregateReadingsUseCase>();
        services.AddScoped<ReadAlertsUseCase>();
        return services;
    }
}
