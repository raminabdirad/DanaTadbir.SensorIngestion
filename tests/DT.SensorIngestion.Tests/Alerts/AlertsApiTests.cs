using System.Net;
using System.Text.Json;
using DT.SensorIngestion.Domain.Rules;
using DT.SensorIngestion.Infrastructure.Repo;
using DT.SensorIngestion.Tests.Processing;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DT.SensorIngestion.Tests.Alerts;

public class AlertsApiTests : IClassFixture<WebApplicationFactory<Api.Program>>
{
    private readonly WebApplicationFactory<Api.Program> _factory;

    public AlertsApiTests(WebApplicationFactory<Api.Program> factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClient(string databasePath) =>
        _factory.WithWebHostBuilder(host => host.UseSetting("Database:FilePath", databasePath)).CreateClient();

    [Fact]
    public async Task Get_alerts_returns_the_stored_alert_and_filters_are_optional()
    {
        var db = Path.Combine(Path.GetTempPath(), $"sensor-{Guid.NewGuid():N}.db");
        var lines = new[]
        {
            "{\"deviceId\":\"PUMP-01\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:00:40Z\",\"value\":70,\"seq\":3}",
            "{\"deviceId\":\"PUMP-01\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:00:00Z\",\"value\":90,\"seq\":1}",
            "{\"deviceId\":\"PUMP-01\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:00:20Z\",\"value\":95,\"seq\":2}"
        };
        var rules = new[]
        {
            new RuleEntity("overheating", "Overheating", true, "temperature", "PUMP-01", "SustainedAbove", 80m, null, null, 30)
        };

        try
        {
            using (var repo = new SqliteRepo(db))
                ProcessRunnerHelper.Run(repo, lines, rules);

            var client = CreateClient(db);
            var all = await client.GetAsync("/alerts");
            var filtered = await client.GetAsync("/alerts?device=PUMP-01&metric=temperature&rule=overheating");
            var none = await client.GetAsync("/alerts?device=FAN-03");
            var after = await client.GetAsync("/alerts?from=2025-06-01T09:00:00Z");

            Assert.Equal(HttpStatusCode.OK, all.StatusCode);
            var alert = Assert.Single(await Read(all));
            Assert.Equal("overheating", alert.GetProperty("ruleId").GetString());
            Assert.Equal("PUMP-01", alert.GetProperty("deviceId").GetString());
            Assert.Equal("temperature", alert.GetProperty("metric").GetString());
            Assert.Equal(DateTimeOffset.Parse("2025-06-01T08:00:00Z"), alert.GetProperty("startTs").GetDateTimeOffset());
            Assert.Equal(DateTimeOffset.Parse("2025-06-01T08:00:40Z"), alert.GetProperty("endTs").GetDateTimeOffset());
            Assert.Equal(95m, alert.GetProperty("peak").GetDecimal());
            Assert.Single(await Read(filtered));
            Assert.Empty(await Read(none));
            Assert.Empty(await Read(after));
        }
        finally
        {
            if (File.Exists(db))
                File.Delete(db);
        }
    }

    [Fact]
    public async Task Get_alerts_rejects_a_timestamp_that_is_not_utc()
    {
        var response = await _factory.CreateClient().GetAsync("/alerts?from=2025-06-01T08:00:00");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("'2025-06-01T08:00:00' is not an explicit UTC timestamp.", await response.Content.ReadAsStringAsync());
    }

    private static async Task<List<JsonElement>> Read(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.EnumerateArray().Select(alert => alert.Clone()).ToList();
    }
}
