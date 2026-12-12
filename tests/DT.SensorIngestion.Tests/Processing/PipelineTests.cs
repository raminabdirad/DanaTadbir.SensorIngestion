using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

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
                Assert.Equal(2, first.StoredReadings);
                Assert.Equal(1, first.DuplicatesRemoved);
                Assert.Equal(2, repo.CountReadings());
                Assert.Equal(0, repo.CountAlerts());
            }

            using (var repo = new SqliteRepo(db))
            {
                var second = ProcessRunnerHelper.Run(repo, lines, rules);
                Assert.Equal(2, second.StoredReadings);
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
            var buckets = new AggregateReadingsUseCase(repo, new TimeBucketAggregator()).Execute(
                "FAN-03",
                "temperature",
                DateTimeOffset.Parse("2025-06-01T08:13:00Z"),
                DateTimeOffset.Parse("2025-06-01T08:14:00Z"),
                60);

            var bucket = Assert.Single(buckets);
            Assert.Equal(1, bucket.Count);
            Assert.Equal(69.01m, bucket.Max);

            var from = DateTimeOffset.Parse("2025-06-01T08:13:00Z");
            var to = DateTimeOffset.Parse("2025-06-01T08:14:00Z");
            Assert.Equal(69.01m, Assert.Single(repo.GetAcceptableReadings("FAN-03", "temperature", from, to)).Value);
            Assert.Equal(1000000m, Assert.Single(repo.GetUnacceptableReadings("FAN-03", "temperature", from, to)).Value);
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
        var processing = ConfigLoader.Load().Processing;
        var lines = new FolderReadingSource(processing.ReadingsFolderPath).ReadLines();
        var rules = RulesFolderLoader.Load(processing.RulesFolderPath);
        var db = Path.Combine(Path.GetTempPath(), $"sensor-{Guid.NewGuid():N}.db");

        try
        {
            using var repo = new SqliteRepo(db);
            var report = ProcessRunnerHelper.Run(repo, lines, rules);

            Assert.Equal(2150, report.TotalLinesRead);
            Assert.Equal(2149, report.ParsedReadings);
            Assert.Equal(9, report.InvalidRecordsRejected);
            Assert.Equal(38, report.DuplicatesRemoved);
            Assert.Equal(2103, report.StoredReadings);
            Assert.Equal(15, report.RulesLoaded);
            Assert.Equal(2341, report.RuleEvaluationsPerformed);
            Assert.Equal(942, report.UnacceptableReadings);
            Assert.Equal(1161, report.AcceptableReadings);
            Assert.Equal(2612, report.RuleViolations);
            Assert.Equal(29, report.AlertsGenerated);
            Assert.Equal(2103, repo.CountReadings());
            Assert.Equal(29, repo.CountAlerts());

            var second = ProcessRunnerHelper.Run(repo, lines, rules);
            Assert.Equal(report, second);
            Assert.Equal(2103, repo.CountReadings());
            Assert.Equal(29, repo.CountAlerts());
        }
        finally
        {
            if (File.Exists(db))
                File.Delete(db);
        }
    }

    [Fact]
    public void A_sustained_alert_is_stored_and_read_back()
    {
        var db = TempDb();
        try
        {
            using var repo = new SqliteRepo(db);
            var report = ProcessRunnerHelper.Run(repo, SustainedLines(), SustainedRule());

            Assert.Equal(1, report.AlertsGenerated);
            var alert = Assert.Single(repo.GetAlerts());
            Assert.Equal("overheating", alert.RuleId);
            Assert.Equal("PUMP-01", alert.DeviceId);
            Assert.Equal("temperature", alert.Metric);
            Assert.Equal(Utc("2025-06-01T08:00:00Z"), alert.StartTs);
            Assert.Equal(Utc("2025-06-01T08:00:40Z"), alert.EndTs);
            Assert.Equal(95m, alert.Peak);
        }
        finally
        {
            File.Delete(db);
        }
    }

    [Fact]
    public void Second_process_does_not_store_a_second_copy_of_an_alert()
    {
        var db = TempDb();
        try
        {
            using (var repo = new SqliteRepo(db))
                ProcessRunnerHelper.Run(repo, SustainedLines(), SustainedRule());

            using var again = new SqliteRepo(db);
            var report = ProcessRunnerHelper.Run(again, SustainedLines(), SustainedRule());

            Assert.Equal(1, report.AlertsGenerated);
            var alert = Assert.Single(again.GetAlerts());
            Assert.Equal(95m, alert.Peak);
            Assert.Equal(Utc("2025-06-01T08:00:00Z"), alert.StartTs);
        }
        finally
        {
            File.Delete(db);
        }
    }

    [Fact]
    public void Fractional_seconds_survive_a_round_trip_and_stay_distinct()
    {
        var db = TempDb();
        var lines = new[]
        {
            "{\"deviceId\":\"PUMP-01\",\"metric\":\"pressure\",\"ts\":\"2025-06-01T08:00:00.1000000Z\",\"value\":1.5,\"seq\":1}",
            "{\"deviceId\":\"PUMP-01\",\"metric\":\"pressure\",\"ts\":\"2025-06-01T08:00:00.9000000Z\",\"value\":2.5,\"seq\":1}"
        };

        try
        {
            using var repo = new SqliteRepo(db);
            var report = ProcessRunnerHelper.Run(repo, lines, []);

            Assert.Equal(2, report.StoredReadings);
            Assert.Equal(2, repo.CountReadings());
            var stored = repo.GetAcceptableReadings(
                "PUMP-01",
                "pressure",
                Utc("2025-06-01T08:00:00Z"),
                Utc("2025-06-01T08:00:01Z"));
            Assert.Equal(
                [Utc("2025-06-01T08:00:00.1000000Z"), Utc("2025-06-01T08:00:00.9000000Z")],
                stored.Select(r => r.Timestamp));
        }
        finally
        {
            File.Delete(db);
        }
    }

    [Fact]
    public void A_rejected_line_is_reported_through_the_logger()
    {
        var db = TempDb();
        var logger = new RecordingProcessLogger();
        try
        {
            using var repo = new SqliteRepo(db);
            ProcessRunnerHelper.Run(repo, ["not json"], [], logger);

            var warning = Assert.Single(logger.WarningMessages);
            Assert.Contains("Malformed JSON.", warning);
            Assert.Empty(logger.InformationMessages);
        }
        finally
        {
            File.Delete(db);
        }
    }

    private static string TempDb() => Path.Combine(Path.GetTempPath(), $"sensor-{Guid.NewGuid():N}.db");

    private static DateTimeOffset Utc(string text) => DateTimeOffset.Parse(text);

    private static IList<RuleEntity> SustainedRule() =>
    [
        new RuleEntity("overheating", "Overheating", true, "temperature", "PUMP-01", "SustainedAbove", 80m, null, null, 30)
    ];

    private static IList<string> SustainedLines() =>
    [
        "{\"deviceId\":\"PUMP-01\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:00:40Z\",\"value\":70,\"seq\":3}",
        "{\"deviceId\":\"PUMP-01\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:00:00Z\",\"value\":90,\"seq\":1}",
        "{\"deviceId\":\"PUMP-01\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:00:20Z\",\"value\":95,\"seq\":2}"
    ];

    private sealed class RecordingProcessLogger : IProcessLogger
    {
        public List<string> InformationMessages { get; } = [];

        public List<string> WarningMessages { get; } = [];

        public void Information(string message) => InformationMessages.Add(message);

        public void Warning(string message) => WarningMessages.Add(message);
    }
}
