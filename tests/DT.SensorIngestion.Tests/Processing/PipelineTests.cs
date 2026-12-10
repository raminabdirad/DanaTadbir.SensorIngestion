using DT.SensorIngestion.Application.Aggregation;
using DT.SensorIngestion.Domain.Rules;
using DT.SensorIngestion.Infrastructure.Rules;
using DT.SensorIngestion.Infrastructure.Repo;

namespace DT.SensorIngestion.Tests.Processing;

public class PipelineTests
{
    [Fact]
    public void Second_process_does_not_duplicate_rows_or_flip_first_wins()
    {
        var db = Path.Combine(Path.GetTempPath(), $"sensor-{Guid.NewGuid():N}.db");
        var lines = new[]
        {
            "{\"deviceId\":\"PUMP-02\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:26:00Z\",\"value\":74.851,\"seq\":1787}",
            "{\"deviceId\":\"PUMP-02\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:26:00Z\",\"value\":72.121,\"seq\":1787}",
            "{\"deviceId\":\"PUMP-02\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:26:10Z\",\"value\":100,\"seq\":1788}"
        };
        var rules = new[]
        {
            new RuleEntity("hot", "hot", true, "temperature", "PUMP-02", "GreaterThan", 80m, null, null, null)
        };

        try
        {
            using (var repo = new SqliteRepo(db))
            {
                var first = ProcessRunnerHelper.Run(repo, lines, rules);
                Assert.Equal(2, first.Report.StoredReadings);
                Assert.Equal(1, first.Report.DuplicatesRemoved);
                Assert.Equal(2, repo.CountReadings());
                Assert.Equal(0, repo.CountAlerts());
            }

            using (var repo = new SqliteRepo(db))
            {
                var second = ProcessRunnerHelper.Run(repo, lines, rules);
                Assert.Equal(2, second.Report.StoredReadings);
                Assert.Equal(2, repo.CountReadings());
                var kept = repo.GetAcceptableReadings("PUMP-02", "temperature", DateTimeOffset.Parse("2025-06-01T08:26:00Z"), DateTimeOffset.Parse("2025-06-01T08:26:10Z"));
                Assert.Equal(74.851m, Assert.Single(kept).Value);
            }
        }
        finally
        {
            if (File.Exists(db))
                File.Delete(db);
        }
    }

    [Fact]
    public void Aggregate_excludes_an_unacceptable_spike()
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
            using var repo = new SqliteRepo(db);
            ProcessRunnerHelper.Run(repo, lines, rules);
            var buckets = new AggregateReadingsUseCase(repo).Execute(
                "FAN-03",
                "temperature",
                DateTimeOffset.Parse("2025-06-01T08:13:00Z"),
                DateTimeOffset.Parse("2025-06-01T08:14:00Z"),
                60);

            var bucket = Assert.Single(buckets);
            Assert.Equal(1, bucket.Count);
            Assert.Equal(69.01m, bucket.Max);
        }
        finally
        {
            if (File.Exists(db))
                File.Delete(db);
        }
    }

    [Fact]
    public void Real_file_matches_the_locked_counters()
    {
        var root = RepoRoot();
        var lines = File.ReadAllLines(Path.Combine(root, "data", "readings.jsonl"));
        var rules = RulesFileLoader.Load(Path.Combine(root, "data", "rules.json"));
        var db = Path.Combine(Path.GetTempPath(), $"sensor-{Guid.NewGuid():N}.db");

        try
        {
            using var repo = new SqliteRepo(db);
            var outcome = ProcessRunnerHelper.Run(repo, lines, rules);
            var report = outcome.Report;

            Assert.Equal(2150, report.TotalLinesRead);
            Assert.Equal(2149, report.ParsedReadings);
            Assert.Equal(9, report.InvalidRecordsRejected);
            Assert.Equal(38, report.DuplicatesRemoved);
            Assert.Equal(2103, report.StoredReadings);
            Assert.Equal(6, report.RulesLoaded);
            Assert.Equal(2314, report.RuleEvaluationsPerformed);
            Assert.Equal(14, report.UnacceptableReadings);
            Assert.Equal(2089, report.AcceptableReadings);
            Assert.Equal(14, report.RuleViolations);
            Assert.Equal(0, report.AlertsGenerated);
            Assert.Equal(2103, repo.CountReadings());
            Assert.Equal(0, repo.CountAlerts());

            var second = ProcessRunnerHelper.Run(repo, lines, rules);
            Assert.Equal(report, second.Report);
            Assert.Equal(2103, repo.CountReadings());
            Assert.Equal(0, repo.CountAlerts());
        }
        finally
        {
            if (File.Exists(db))
                File.Delete(db);
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DanaTadbir.SensorIngestion.sln")))
            dir = dir.Parent;

        return dir?.FullName ?? throw new InvalidOperationException("Solution root was not found.");
    }
}
