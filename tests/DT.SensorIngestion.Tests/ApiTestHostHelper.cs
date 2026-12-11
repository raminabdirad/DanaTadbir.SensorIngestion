namespace DT.SensorIngestion.Tests;

internal static class ApiTestHostHelper
{
    // The test host starts the real app. With the startup run on, it would process the shipped folders before every test,
    // so I switch it off here by default. Only the tests that check the startup run turn it back on.
    public static WebApplicationFactory<Api.Program> WithoutStartupRun(this WebApplicationFactory<Api.Program> factory) =>
        factory.WithWebHostBuilder(host => host.UseSetting("Processing:RunOnStartup", "false"));

    // I replace the repo registration, so the host uses a temporary database and never touches the real one.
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
