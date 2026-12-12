using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace DT.SensorIngestion.Tests.Domain;

public class DomainTests
{
    private static readonly IEnumerable<IOperator> Operators = OperatorRegistry.GetAll();
    private static readonly IEnumerable<IPointOperator> PointOperators = Operators.OfType<IPointOperator>().ToList();
    private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(5);

    [Fact]
    public void Parser_rejects_malformed_and_semantic_rows_and_keeps_extra_fields()
    {
        Assert.False(ReadingParser.Parse("{\"deviceId\": \"PUMP-01\"").ParsedJson);
        Assert.Null(ReadingParser.Parse("{\"deviceId\":\"PUMP-02\",\"metric\":\"pressure\",\"ts\":\"2025-06-01T08:02:00Z\",\"value\":null,\"seq\":1520}").Reading);
        Assert.Null(ReadingParser.Parse("{\"deviceId\":\"COMP-01\",\"metric\":\"vibration\",\"ts\":\"2025-06-01T08:08:20Z\",\"value\":\"NaN\",\"seq\":1200}").Reading);
        Assert.Null(ReadingParser.Parse("{\"deviceId\":\"COMP-01\",\"metric\":\"temperature\",\"ts\":\"2025-06-31T08:04:10Z\",\"value\":70.1,\"seq\":2993}").Reading);
        Assert.Null(ReadingParser.Parse("{\"deviceId\":\"PUMP-01\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:00:05\",\"value\":70.5,\"seq\":2790}").Reading);
        Assert.Null(ReadingParser.Parse("{\"deviceId\":\"\",\"metric\":\"pressure\",\"ts\":\"2025-06-01T08:11:40Z\",\"value\":5.1,\"seq\":2600}").Reading);

        var kept = ReadingParser.Parse("{\"deviceId\":\"COMP-01\",\"metric\":\"pressure\",\"ts\":\"2025-06-01T08:15:00Z\",\"value\":4.9,\"seq\":2590,\"unit\":\"bar\"}");
        Assert.Equal(4.9m, kept.Reading!.Value);
    }

    [Fact]
    public void Dedup_is_first_wins_on_the_quadruple_and_keeps_distinct_seq()
    {
        var ts = Utc("2025-06-01T08:00:00Z");
        var rows = new[]
        {
            new ReadingEntity("PUMP-01", "temperature", ts, 1m, 1),
            new ReadingEntity("PUMP-01", "temperature", ts, 9m, 1),
            new ReadingEntity("PUMP-01", "temperature", ts, 3m, 2)
        };

        var kept = DeduplicationHelper.FirstWins(rows, out var removed);
        Assert.Equal(1, removed);
        Assert.Equal(2, kept.Count);
        Assert.Equal(1m, kept[0].Value);
        Assert.Equal(2, kept[1].Seq);
    }

    [Fact]
    public void Point_operators_cover_boundaries()
    {
        var reading = Sample(70m);
        Assert.Null(Eval("GreaterThan", reading, threshold: 70m));
        Assert.NotNull(Eval("GreaterThan", reading with { Value = 70.1m }, threshold: 70m));
        Assert.NotNull(Eval("GreaterThanOrEqual", reading, threshold: 70m));
        Assert.NotNull(Eval("LessThan", reading with { Value = -1m }, threshold: 0m));
        Assert.Null(Eval("LessThan", reading, threshold: 0m));
        Assert.NotNull(Eval("LessThanOrEqual", reading, threshold: 70m));
        Assert.NotNull(Eval("Equal", reading, threshold: 70m));
        Assert.Null(Eval("Equal", reading, threshold: 70.1m));

        var between = new RuleEntity("b", "b", true, "temperature", null, "Between", null, 1m, 3m, null);
        Assert.NotNull(PointOperators.Single(o => o.Name == "Between").EvaluatePoint(between, reading with { Value = 1m }));
        Assert.NotNull(PointOperators.Single(o => o.Name == "Between").EvaluatePoint(between, reading with { Value = 3m }));
        Assert.Null(PointOperators.Single(o => o.Name == "Between").EvaluatePoint(between, reading with { Value = 0m }));
    }

    [Fact]
    public void Disabled_and_device_scope_and_no_rule_are_applied()
    {
        var rules = new[]
        {
            new RuleEntity("off", "off", false, "temperature", null, "GreaterThan", 0m, null, null, null),
            new RuleEntity("pump", "pump", true, "temperature", "PUMP-02", "GreaterThan", 10m, null, null, null)
        };

        var pump01 = EvaluationEngine.Evaluate([Sample(50m)], rules, Operators, Cooldown);
        Assert.True(pump01.Evaluations[0].Acceptable);
        Assert.Equal(0, pump01.RuleEvaluationsPerformed);

        var pump02 = EvaluationEngine.Evaluate(
            [Sample(50m) with { DeviceId = "PUMP-02" }],
            rules,
            Operators,
            Cooldown);
        Assert.False(pump02.Evaluations[0].Acceptable);
        Assert.Equal("pump", pump02.Evaluations[0].Violations[0].RuleId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sustained_above_uses_event_time_and_exact_thirty_seconds(bool reversed)
    {
        var rule = Sustained();
        var op = new SustainedAboveOperator();
        var series = new List<ReadingEntity>
        {
            At(0, 81m),
            At(10, 84m),
            At(20, 82m),
            At(30, 80m)
        };
        if (reversed)
            series.Reverse();

        var episodes = op.EvaluateSeries(rule, series);
        var episode = Assert.Single(episodes);
        Assert.Equal(Utc("2025-06-01T08:00:00Z"), episode.StartTs);
        Assert.Equal(Utc("2025-06-01T08:00:30Z"), episode.EndTs);
        Assert.Equal(84m, episode.Peak);
        Assert.DoesNotContain(episode.AboveReadings, r => r.Value == 80m);

        var shortSeries = new[] { At(0, 90m), At(10, 90m), At(20, 70m) };
        Assert.Empty(op.EvaluateSeries(rule, shortSeries));
        Assert.Empty(op.EvaluateSeries(rule, [At(0, 100m), At(10, 69m)]));
    }

    [Fact]
    public void Open_episode_ends_at_the_last_sample()
    {
        var episodes = new SustainedAboveOperator().EvaluateSeries(
            Sustained(),
            [At(0, 81m), At(10, 82m), At(20, 83m), At(30, 84m)]);
        var episode = Assert.Single(episodes);
        Assert.Equal(Utc("2025-06-01T08:00:30Z"), episode.EndTs);
        Assert.Equal(84m, episode.Peak);
        Assert.Equal(4, episode.AboveReadings.Count);
    }

    [Fact]
    public void Cooldown_suppresses_a_gap_of_five_minutes_or_less()
    {
        var first = Episode(Utc("2025-06-01T08:00:00Z"), Utc("2025-06-01T08:00:40Z"), 90m);
        var fourMinutes = Episode(Utc("2025-06-01T08:04:40Z"), Utc("2025-06-01T08:05:20Z"), 91m);
        var exact = Episode(Utc("2025-06-01T08:05:40Z"), Utc("2025-06-01T08:06:20Z"), 92m);
        var sixMinutes = Episode(Utc("2025-06-01T08:06:41Z"), Utc("2025-06-01T08:07:20Z"), 93m);

        var suppressed = AlertPolicy.Select([first, fourMinutes], Cooldown);
        Assert.Single(suppressed);

        var exactGap = AlertPolicy.Select([first, exact], Cooldown);
        Assert.Single(exactGap);

        var separate = AlertPolicy.Select([first, sixMinutes], Cooldown);
        Assert.Equal(2, separate.Count);
        Assert.Equal(90m, separate[0].Peak);
        Assert.Equal(93m, separate[1].Peak);
    }

    [Fact]
    public void Classification_marks_confirmed_episode_samples_and_keeps_the_end_marker()
    {
        var rules = new[] { Sustained() };
        var readings = new[] { At(0, 81m), At(10, 82m), At(20, 83m), At(30, 70m) };
        var outcome = EvaluationEngine.Evaluate(readings, rules, Operators, Cooldown);

        Assert.Single(outcome.Alerts);
        Assert.Equal(3, outcome.UnacceptableReadings.Count);
        Assert.Single(outcome.AcceptableReadings);
        Assert.Equal(70m, outcome.AcceptableReadings[0].Value);
        Assert.True(outcome.Evaluations[^1].Acceptable);
        Assert.All(outcome.Evaluations.Take(3), e => Assert.Contains(e.Violations, v => v.RuleId == "overheating-sustained"));
    }

    [Fact]
    public void An_unknown_operator_fails_the_run_instead_of_being_skipped()
    {
        var rule = new RuleEntity("x", "x", true, "temperature", null, "NotARealOperator", 1m, null, null, null);

        var error = Assert.Throws<InvalidOperationException>(() =>
            EvaluationEngine.Evaluate([Sample(1m)], [rule], Operators, Cooldown));

        Assert.Contains("NotARealOperator", error.Message);
        Assert.Contains("'x'", error.Message);
    }

    [Fact]
    public void Suppressed_episode_stays_unacceptable_without_a_second_alert()
    {
        var rules = new[] { Sustained() };
        var readings = new List<ReadingEntity>
        {
            At(0, 81m), At(10, 81m), At(20, 81m), At(30, 70m),
            At(70, 82m), At(80, 82m), At(90, 82m), At(100, 70m)
        };
        var outcome = EvaluationEngine.Evaluate(readings, rules, Operators, Cooldown);
        Assert.Single(outcome.Alerts);
        Assert.Equal(6, outcome.Evaluations.Count(e => !e.Acceptable));
    }

    [Fact]
    public void Aggregate_omits_empty_buckets_and_a_partial_tail()
    {
        var from = Utc("2025-06-01T08:00:05Z");
        var readings = new[]
        {
            new ReadingEntity("PUMP-01", "temperature", Utc("2025-06-01T08:00:10Z"), 10m, 1),
            new ReadingEntity("PUMP-01", "temperature", Utc("2025-06-01T08:00:20Z"), 30m, 2),
            new ReadingEntity("PUMP-01", "temperature", Utc("2025-06-01T08:00:22Z"), 12m, 3)
        };

        var buckets = new TimeBucketAggregator().Aggregate(readings, from, Utc("2025-06-01T08:00:30Z"), 10);
        Assert.Equal(2, buckets.Count);
        Assert.Equal(from, buckets[0].BucketStart);
        Assert.Equal(1, buckets[0].Count);
        Assert.Equal(10m, buckets[0].Average);
        Assert.Equal(2, buckets[1].Count);
        Assert.Equal(21m, buckets[1].Average);
        Assert.Equal(12m, buckets[1].Min);
        Assert.Equal(30m, buckets[1].Max);
    }

    private static RuleViolationModel? Eval(string name, ReadingEntity reading, decimal threshold)
    {
        var rule = new RuleEntity("r", "r", true, reading.Metric, null, name, threshold, null, null, null);
        return PointOperators.Single(o => o.Name == name).EvaluatePoint(rule, reading);
    }

    private static ReadingEntity Sample(decimal value) =>
        new("PUMP-01", "temperature", Utc("2025-06-01T08:00:00Z"), value, 1);

    private static ReadingEntity At(int seconds, decimal value) =>
        new("PUMP-01", "temperature", Utc("2025-06-01T08:00:00Z").AddSeconds(seconds), value, seconds);

    private static RuleEntity Sustained() =>
        new("overheating-sustained", "Overheating Sustained", true, "temperature", "PUMP-01", "SustainedAbove", 80m, null, null, 30);

    private static SustainedEpisodeModel Episode(DateTimeOffset start, DateTimeOffset end, decimal peak) =>
        new("overheating-sustained", "PUMP-01", "temperature", start, end, peak, []);

    private static DateTimeOffset Utc(string text) => DateTimeOffset.Parse(text);
}
