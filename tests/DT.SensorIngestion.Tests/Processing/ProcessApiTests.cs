using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using DT.SensorIngestion.Api.Models;
using DT.SensorIngestion.Api.Processing;
using Xunit;

namespace DT.SensorIngestion.Tests.Processing;

public class ProcessApiTests : IClassFixture<WebApplicationFactory<Api.Program>>
{
    private readonly WebApplicationFactory<Api.Program> _factory;

    public ProcessApiTests(WebApplicationFactory<Api.Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Post_process_runs_the_configured_folders_and_a_second_call_gives_the_same_report()
    {
        var db = TempDb();
        try
        {
            var client = _factory.WithDatabase(db).CreateClient();

            var first = await client.GetAsync("/process");
            var second = await client.GetAsync("/process");
            var alerts = await client.GetAsync("/alerts");

            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            using var report = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
            Assert.Equal(2150, report.RootElement.GetProperty("totalLinesRead").GetInt32());
            Assert.Equal(2103, report.RootElement.GetProperty("storedReadings").GetInt32());
            Assert.Equal(29, report.RootElement.GetProperty("alertsGenerated").GetInt32());

            using var again = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
            Assert.Equal(report.RootElement.ToString(), again.RootElement.ToString());

            using var stored = JsonDocument.Parse(await alerts.Content.ReadAsStringAsync());
            Assert.Equal(29, stored.RootElement.GetArrayLength());
        }
        finally
        {
            DeleteDb(db);
        }
    }

    [Fact]
    public async Task Post_is_not_allowed_on_the_process_route()
    {
        var response = await _factory.WithoutStartupRun().CreateClient().PostAsync("/process", content: null);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task The_startup_run_processes_the_folders_when_it_is_enabled()
    {
        var db = TempDb();
        try
        {
            var client = _factory.WithDatabase(db, runOnStartup: true).CreateClient();

            using var alerts = JsonDocument.Parse(await client.GetStringAsync("/alerts"));
            Assert.Equal(29, alerts.RootElement.GetArrayLength());
        }
        finally
        {
            DeleteDb(db);
        }
    }

    [Fact]
    public async Task The_startup_run_does_nothing_when_it_is_switched_off()
    {
        var db = TempDb();
        try
        {
            var client = _factory.WithDatabase(db, runOnStartup: false).CreateClient();

            using var alerts = JsonDocument.Parse(await client.GetStringAsync("/alerts"));
            Assert.Equal(0, alerts.RootElement.GetArrayLength());
        }
        finally
        {
            DeleteDb(db);
        }
    }

    [Fact]
    public async Task A_second_run_is_refused_while_the_first_one_is_still_going()
    {
        var db = TempDb();
        try
        {
            var config = ConfigLoader.Load();
            var logger = new BlockingProcessLogger();
            var services = new ServiceCollection();
            services.AddRepoOperatorsAndUseCases(config);
            services.AddScoped<ISensorRepo>(_ => new SqliteRepo(db));
            services.AddSingleton<IProcessLogger>(logger);
            using var provider = services.BuildServiceProvider();
            var coordinator = new ProcessRunCoordinator(
                provider.GetRequiredService<IServiceScopeFactory>(),
                config,
                logger);

            var first = Task.Run(coordinator.TryRun);
            Assert.True(logger.Entered.Wait(TimeSpan.FromSeconds(10)), "The first run never started.");

            Assert.Null(coordinator.TryRun());

            logger.Release.Set();
            Assert.NotNull(await first);
            Assert.NotNull(coordinator.TryRun());
        }
        finally
        {
            DeleteDb(db);
        }
    }

    [Fact]
    public async Task A_missing_folder_gives_a_clear_message_and_a_500()
    {
        var db = TempDb();
        try
        {
            var client = _factory.WithWebHostBuilder(host =>
            {
                host.UseSetting("Processing:RunOnStartup", "false");
                host.ConfigureServices(services =>
                {
                    services.AddScoped<ISensorRepo>(_ => new SqliteRepo(db));

                    var config = ConfigLoader.Load();
                    var broken = new ConfigModel
                    {
                        Database = config.Database,
                        Api = config.Api,
                        Processing = new ProcessingConfigModel
                        {
                            ReadingsFolder = "no-such-folder",
                            RulesFolder = config.Processing.RulesFolder,
                            RunOnStartup = false,
                            AlertCooldownMinutes = config.Processing.AlertCooldownMinutes,
                            RejectedLineMaxLength = config.Processing.RejectedLineMaxLength,
                            TimestampFormat = config.Processing.TimestampFormat
                        }
                    };
                    services.AddSingleton(broken);
                });
            }).CreateClient();

            var response = await client.GetAsync("/process");

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Contains("no-such-folder", await response.Content.ReadAsStringAsync());
        }
        finally
        {
            DeleteDb(db);
        }
    }

    private static string TempDb() => Path.Combine(Path.GetTempPath(), $"sensor-{Guid.NewGuid():N}.db");

    private static void DeleteDb(string db)
    {
        if (File.Exists(db))
            File.Delete(db);
    }

    // The first log line of a run waits here, so the test can start a second run while the first one is still inside.
    private sealed class BlockingProcessLogger : IProcessLogger
    {
        private int _blocked;

        public ManualResetEventSlim Entered { get; } = new(false);

        public ManualResetEventSlim Release { get; } = new(false);

        public void Information(string message) => Block();

        public void Warning(string message) => Block();

        private void Block()
        {
            if (Interlocked.Exchange(ref _blocked, 1) == 1)
                return;

            Entered.Set();
            Release.Wait(TimeSpan.FromSeconds(30));
        }
    }
}
