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
    public async Task Get_aggregate_without_from_to_and_bucket_size_returns_everything_in_60_second_buckets()
    {
        var db = Path.Combine(Path.GetTempPath(), $"sensor-{Guid.NewGuid():N}.db");
        var lines = new[]
        {
            "{\"deviceId\":\"FAN-03\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:13:10Z\",\"value\":69,\"seq\":1}",
            "{\"deviceId\":\"FAN-03\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:13:20Z\",\"value\":1000000,\"seq\":2}",
            "{\"deviceId\":\"FAN-03\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:14:30Z\",\"value\":70,\"seq\":3}",
            "{\"deviceId\":\"FAN-03\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:16:05Z\",\"value\":71,\"seq\":4}"
        };
        var rules = new[]
        {
            new RuleEntity("temp-spike", "Temperature Spike", true, "temperature", null, "GreaterThan", 80m, null, null, null)
        };

        try
        {
            using (var repo = new SqliteRepo(db))
                ProcessRunnerHelper.Run(repo, lines, rules);

            var response = await CreateClient(db).GetAsync("/aggregate?device=FAN-03&metric=temperature");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var buckets = document.RootElement.EnumerateArray().ToList();
            Assert.Equal(3, buckets.Count);
            Assert.Equal(DateTimeOffset.Parse("2025-06-01T08:13:10Z"), buckets[0].GetProperty("start").GetDateTimeOffset());
            Assert.Equal(69m, buckets[0].GetProperty("max").GetDecimal());
            Assert.Equal(70m, buckets[1].GetProperty("average").GetDecimal());
            Assert.Equal(71m, buckets[2].GetProperty("average").GetDecimal());
        }
        finally
        {
            if (File.Exists(db))
                File.Delete(db);
        }
    }

    [Fact]
    public async Task Get_aggregate_rejects_a_bucket_size_that_is_not_a_positive_integer()
    {
        var response = await _factory.CreateClient().GetAsync("/aggregate?device=FAN-03&metric=temperature&bucketSeconds=0");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("bucketSeconds must be a positive integer.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Get_aggregate_rejects_a_missing_parameter()
    {
        var response = await _factory.CreateClient().GetAsync("/aggregate");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("device is required.", await response.Content.ReadAsStringAsync());
    }
}
