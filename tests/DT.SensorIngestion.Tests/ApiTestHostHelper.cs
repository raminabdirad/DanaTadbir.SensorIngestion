namespace DT.SensorIngestion.Tests;

internal static class ApiTestHostHelper
{
    // Startup processing is off by default so the test host does not process the shipped folders.
    public static WebApplicationFactory<Api.Program> WithoutStartupRun(this WebApplicationFactory<Api.Program> factory) =>
        factory.WithWebHostBuilder(host => host.UseSetting("Processing:RunOnStartup", "false"));

    public static WebApplicationFactory<Api.Program> WithDatabase(
        this WebApplicationFactory<Api.Program> factory,
        string databasePath,
        bool runOnStartup = false) =>
        factory.WithWebHostBuilder(host =>
        {
            host.UseSetting("Processing:RunOnStartup", runOnStartup ? "true" : "false");
            host.ConfigureServices(services => services.AddScoped<ISensorRepo>(_ => new SqliteRepo(databasePath)));
        });
}
