using System.Net;
using System.Text.Json;
using DT.SensorIngestion.Domain.Rules;
using DT.SensorIngestion.Infrastructure.Repo;
using DT.SensorIngestion.Tests.Processing;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DT.SensorIngestion.Tests.Aggregation;

public class AggregateApiTests : IClassFixture<WebApplicationFactory<Api.Program>>
{
    private readonly WebApplicationFactory<Api.Program> _factory;

    public AggregateApiTests(WebApplicationFactory<Api.Program> factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClient(string databasePath) =>
        _factory.WithWebHostBuilder(host => host.UseSetting("Database:FilePath", databasePath)).CreateClient();

    [Fact]
    public async Task Get_aggregate_returns_acceptable_buckets()
    {
        var db = Path.Combine(Path.GetTempPath(), $"sensor-{Guid.NewGuid():N}.db");
        var lines = new[]
        {
            "{\"deviceId\":\"FAN-03\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:13:10Z\",\"value\":69.01,\"seq\":1}",
            "{\"deviceId\":\"FAN-03\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:13:20Z\",\"value\":1000000,\"seq\":2}"
        };
        var rules = new[]
        {
            new RuleEntity("temp-spike", "Temperature Spike", true, "temperature", null, "GreaterThan", 80m, null, null, null)
        };

        try
        {
            using (var repo = new SqliteRepo(db))
                ProcessRunnerHelper.Run(repo, lines, rules);

            var response = await CreateClient(db).GetAsync(
                "/aggregate?device=FAN-03&metric=temperature&from=2025-06-01T08:13:00Z&to=2025-06-01T08:14:00Z&bucketSeconds=60");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var bucket = Assert.Single(document.RootElement.EnumerateArray());
            Assert.Equal(DateTimeOffset.Parse("2025-06-01T08:13:00Z"), bucket.GetProperty("start").GetDateTimeOffset());
            Assert.Equal(1, bucket.GetProperty("count").GetInt32());
            Assert.Equal(69.01m, bucket.GetProperty("average").GetDecimal());
            Assert.Equal(69.01m, bucket.GetProperty("min").GetDecimal());
            Assert.Equal(69.01m, bucket.GetProperty("max").GetDecimal());
        }
        finally
        {
            if (File.Exists(db))
                File.Delete(db);
        }
    }

    [Fact]
    public async Task Get_aggregate_rejects_a_missing_parameter()
    {
        var response = await _factory.CreateClient().GetAsync("/aggregate");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("device is required.", await response.Content.ReadAsStringAsync());
    }
}
