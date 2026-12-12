using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace DT.SensorIngestion.Tests.Aggregation;

public class TimeBucketAggregatorTests
{
    private static readonly DateTimeOffset Eight = Utc("2025-06-01T08:00:00Z");
    private readonly TimeBucketAggregator _aggregator = new();

    [Fact]
    public void Several_buckets_have_the_right_count_average_min_and_max()
    {
        var readings = new[]
        {
            Reading("08:00:10", 60m), Reading("08:00:40", 70m),
            Reading("08:01:15", 75m), Reading("08:01:45", 80m),
            Reading("08:02:10", 65m), Reading("08:02:50", 85m)
        };

        var buckets = _aggregator.Aggregate(readings, Eight, Eight.AddMinutes(3), 60);

        Assert.Equal(3, buckets.Count);
        AssertBucket(buckets[0], Eight, 2, 65m, 60m, 70m);
        AssertBucket(buckets[1], Eight.AddMinutes(1), 2, 77.5m, 75m, 80m);
        AssertBucket(buckets[2], Eight.AddMinutes(2), 2, 75m, 65m, 85m);
    }

    [Fact]
    public void Unsorted_input_gives_chronological_buckets()
    {
        var readings = new[]
        {
            Reading("08:02:10", 65m), Reading("08:00:40", 70m), Reading("08:01:45", 80m),
            Reading("08:02:50", 85m), Reading("08:00:10", 60m), Reading("08:01:15", 75m)
        };

        var buckets = _aggregator.Aggregate(readings, Eight, Eight.AddMinutes(3), 60);

        Assert.Equal([Eight, Eight.AddMinutes(1), Eight.AddMinutes(2)], buckets.Select(b => b.BucketStart));
        Assert.Equal([65m, 77.5m, 75m], buckets.Select(b => b.Average));
    }

    [Fact]
    public void A_reading_on_a_bucket_boundary_belongs_to_the_bucket_that_starts_there()
    {
        var readings = new[] { Reading("08:00:59.9999999", 1m), Reading("08:01:00", 2m), Reading("08:02:00", 3m) };

        var buckets = _aggregator.Aggregate(readings, Eight, Eight.AddMinutes(3), 60);

        Assert.Equal(3, buckets.Count);
        AssertBucket(buckets[0], Eight, 1, 1m, 1m, 1m);
        AssertBucket(buckets[1], Eight.AddMinutes(1), 1, 2m, 2m, 2m);
        AssertBucket(buckets[2], Eight.AddMinutes(2), 1, 3m, 3m, 3m);
    }

    [Fact]
    public void A_reading_exactly_at_from_is_included()
    {
        var buckets = _aggregator.Aggregate([Reading("08:00:00", 5m)], Eight, Eight.AddMinutes(1), 60);

        AssertBucket(Assert.Single(buckets), Eight, 1, 5m, 5m, 5m);
    }

    [Fact]
    public void A_reading_exactly_at_to_is_excluded()
    {
        var buckets = _aggregator.Aggregate([Reading("08:01:00", 5m)], Eight, Eight.AddMinutes(1), 60);

        Assert.Empty(buckets);
    }

    [Fact]
    public void Readings_before_from_and_after_to_are_ignored()
    {
        var readings = new[]
        {
            Reading("07:59:59.9999999", 100m), Reading("07:00:00", 100m),
            Reading("08:00:30", 10m),
            Reading("08:01:00", 100m), Reading("09:00:00", 100m)
        };

        var buckets = _aggregator.Aggregate(readings, Eight, Eight.AddMinutes(1), 60);

        AssertBucket(Assert.Single(buckets), Eight, 1, 10m, 10m, 10m);
    }

    [Fact]
    public void A_reading_just_before_from_does_not_fall_into_the_first_bucket()
    {
        // Integer division rounds toward zero, so without the range filter this would land in bucket 0.
        var buckets = _aggregator.Aggregate([Reading("07:59:59.9999999", 100m)], Eight, Eight.AddMinutes(1), 60);

        Assert.Empty(buckets);
    }

    [Fact]
    public void Empty_input_gives_no_buckets()
    {
        Assert.Empty(_aggregator.Aggregate([], Eight, Eight.AddMinutes(10), 60));
    }

    [Fact]
    public void Empty_buckets_between_populated_ones_are_left_out()
    {
        var readings = new[] { Reading("08:00:05", 1m), Reading("08:05:05", 2m) };

        var buckets = _aggregator.Aggregate(readings, Eight, Eight.AddMinutes(6), 60);

        Assert.Equal([Eight, Eight.AddMinutes(5)], buckets.Select(b => b.BucketStart));
    }

    [Fact]
    public void An_incomplete_final_bucket_is_dropped()
    {
        var readings = new[] { Reading("08:00:30", 1m), Reading("08:01:30", 2m), Reading("08:02:10", 3m) };

        var buckets = _aggregator.Aggregate(readings, Eight, Eight.AddMinutes(2).AddSeconds(30), 60);

        Assert.Equal([Eight, Eight.AddMinutes(1)], buckets.Select(b => b.BucketStart));
    }

    [Fact]
    public void A_range_shorter_than_one_bucket_gives_no_buckets()
    {
        var buckets = _aggregator.Aggregate([Reading("08:00:10", 1m)], Eight, Eight.AddSeconds(59), 60);

        Assert.Empty(buckets);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void An_invalid_bucket_size_is_rejected(int bucketSeconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _aggregator.Aggregate([], Eight, Eight.AddMinutes(1), bucketSeconds));
    }

    [Fact]
    public void An_empty_or_reversed_range_gives_no_buckets()
    {
        var readings = new[] { Reading("08:00:10", 1m) };

        Assert.Empty(_aggregator.Aggregate(readings, Eight, Eight, 60));
        Assert.Empty(_aggregator.Aggregate(readings, Eight, Eight.AddMinutes(-5), 60));
    }

    [Fact]
    public void Decimal_values_keep_their_precision_in_the_average()
    {
        var readings = new[] { Reading("08:00:01", 1.1m), Reading("08:00:02", 2.2m), Reading("08:00:03", 2.3m) };

        var bucket = Assert.Single(_aggregator.Aggregate(readings, Eight, Eight.AddMinutes(1), 60));

        Assert.Equal(5.6m / 3m, bucket.Average);
        Assert.Equal(1.1m, bucket.Min);
        Assert.Equal(2.3m, bucket.Max);
    }

    [Fact]
    public void Fractional_second_timestamps_are_assigned_by_ticks()
    {
        var readings = new[]
        {
            Reading("08:00:09.9999999", 1m), Reading("08:00:10.0000000", 2m), Reading("08:00:10.5", 4m)
        };

        var buckets = _aggregator.Aggregate(readings, Eight, Eight.AddSeconds(20), 10);

        Assert.Equal(2, buckets.Count);
        AssertBucket(buckets[0], Eight, 1, 1m, 1m, 1m);
        AssertBucket(buckets[1], Eight.AddSeconds(10), 2, 3m, 2m, 4m);
    }

    [Fact]
    public void Buckets_follow_from_and_not_the_clock()
    {
        var from = Utc("2025-06-01T08:00:15Z");
        var readings = new[] { Reading("08:00:20", 1m), Reading("08:01:10", 2m), Reading("08:01:15", 3m), Reading("08:02:30", 4m) };

        var buckets = _aggregator.Aggregate(readings, from, from.AddMinutes(3), 60);

        Assert.Equal([from, from.AddMinutes(1), from.AddMinutes(2)], buckets.Select(b => b.BucketStart));
        Assert.Equal([2, 1, 1], buckets.Select(b => b.Count));
        Assert.Equal(1.5m, buckets[0].Average);
    }

    [Fact]
    public void A_huge_range_with_one_second_buckets_and_few_readings_works()
    {
        // About 3.2e11 possible buckets. The old loop would have to walk all of them, and the int cast would overflow.
        var reading = new ReadingEntity("PUMP-01", "temperature", Utc("2025-06-01T08:00:00.5Z"), 7m, 1);

        var buckets = _aggregator.Aggregate([reading], DateTimeOffset.MinValue, DateTimeOffset.MaxValue, 1);

        var bucket = Assert.Single(buckets);
        Assert.Equal(1, bucket.Count);
        Assert.Equal(7m, bucket.Average);
        Assert.True(bucket.BucketStart <= reading.Timestamp);
        Assert.True(reading.Timestamp < bucket.BucketStart.AddSeconds(1));
    }

    [Fact]
    public void A_bucket_index_above_int_max_is_computed_correctly()
    {
        var from = DateTimeOffset.MinValue;
        var to = from.AddYears(3000);
        var first = new ReadingEntity("PUMP-01", "temperature", Utc("2025-06-01T08:00:00Z"), 1m, 1);
        var second = new ReadingEntity("PUMP-01", "temperature", Utc("2025-06-01T08:00:00.9Z"), 3m, 2);

        var buckets = _aggregator.Aggregate([first, second], from, to, 1);

        var bucket = Assert.Single(buckets);
        var index = (first.Timestamp - from).Ticks / TimeSpan.TicksPerSecond;
        Assert.True(index > int.MaxValue);
        Assert.Equal(from.AddSeconds(index), bucket.BucketStart);
        Assert.Equal(2, bucket.Count);
        Assert.Equal(2m, bucket.Average);
    }

    [Fact]
    public void Output_matches_a_simple_reference_on_generated_data()
    {
        for (var seed = 1; seed <= 25; seed++)
        {
            var random = new Random(seed);
            var from = Eight.AddTicks(random.Next(0, 100_000_000));
            var bucketSeconds = random.Next(1, 301);
            var to = from.AddSeconds(random.Next(1, 3 * 3600)).AddTicks(random.Next(0, 10_000_000));
            var readings = Enumerable.Range(0, random.Next(0, 400))
                .Select(i => new ReadingEntity(
                    "PUMP-01",
                    "temperature",
                    Eight.AddSeconds(random.Next(-600, 4 * 3600)).AddTicks(random.Next(0, 10_000_000)),
                    Math.Round((decimal)random.NextDouble() * 100m, 3),
                    i))
                .ToList();

            var actual = _aggregator.Aggregate(readings, from, to, bucketSeconds);
            var expected = Reference(readings, from, to, bucketSeconds);

            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public void The_use_case_aggregates_only_acceptable_readings_with_no_end_given()
    {
        // The acceptable table is the only input the aggregator gets. This shows the use case keeps the open-ended behaviour.
        var db = Path.Combine(Path.GetTempPath(), $"sensor-{Guid.NewGuid():N}.db");
        var lines = new[]
        {
            "{\"deviceId\":\"FAN-03\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:00:10Z\",\"value\":60,\"seq\":1}",
            "{\"deviceId\":\"FAN-03\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:00:20Z\",\"value\":999,\"seq\":2}",
            "{\"deviceId\":\"FAN-03\",\"metric\":\"temperature\",\"ts\":\"2025-06-01T08:02:10Z\",\"value\":70,\"seq\":3}"
        };
        var rules = new[]
        {
            new RuleEntity("temp-spike", "Temperature Spike", true, "temperature", null, "GreaterThan", 80m, null, null, null)
        };

        try
        {
            using var repo = new SqliteRepo(db);
            ProcessRunnerHelper.Run(repo, lines, rules);

            var buckets = new AggregateReadingsUseCase(repo, _aggregator).Execute("FAN-03", "temperature", null, null, 60);

            Assert.Equal(2, buckets.Count);
            Assert.Equal([60m, 70m], buckets.Select(b => b.Max));
            Assert.Equal([1, 1], buckets.Select(b => b.Count));
        }
        finally
        {
            if (File.Exists(db))
                File.Delete(db);
        }
    }

    // The old bucket-first algorithm, kept here only as the oracle.
    private static List<AggregateBucketModel> Reference(
        IList<ReadingEntity> readings, DateTimeOffset from, DateTimeOffset to, int bucketSeconds)
    {
        var size = TimeSpan.FromSeconds(bucketSeconds);
        var fullBuckets = (to - from).Ticks / size.Ticks;
        var result = new List<AggregateBucketModel>();
        for (long i = 0; i < fullBuckets; i++)
        {
            var start = from + TimeSpan.FromTicks(size.Ticks * i);
            var end = start + size;
            var values = readings.Where(r => r.Timestamp >= start && r.Timestamp < end).Select(r => r.Value).ToList();
            if (values.Count > 0)
                result.Add(new AggregateBucketModel(start, values.Count, values.Sum() / values.Count, values.Min(), values.Max()));
        }

        return result;
    }

    private static void AssertBucket(
        AggregateBucketModel bucket, DateTimeOffset start, int count, decimal average, decimal min, decimal max)
    {
        Assert.Equal(start, bucket.BucketStart);
        Assert.Equal(count, bucket.Count);
        Assert.Equal(average, bucket.Average);
        Assert.Equal(min, bucket.Min);
        Assert.Equal(max, bucket.Max);
    }

    private static ReadingEntity Reading(string time, decimal value) =>
        new("PUMP-01", "temperature", Utc($"2025-06-01T{time}Z"), value, 1);

    private static DateTimeOffset Utc(string text) => DateTimeOffset.Parse(text);
}
