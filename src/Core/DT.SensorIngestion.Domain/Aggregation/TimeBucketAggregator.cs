using System;
using System.Collections.Generic;
using System.Linq;

namespace DT.SensorIngestion.Domain.Aggregation;

/// <summary>Equally sized, non-overlapping buckets. Empty buckets are omitted. A partial tail is omitted.</summary>
public sealed class TimeBucketAggregator : IAggregator
{
    public IList<AggregateBucketModel> Aggregate(
        IList<ReadingEntity> acceptable,
        DateTimeOffset from,
        DateTimeOffset to,
        int bucketSeconds)
    {
        if (bucketSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(bucketSeconds), "Bucket size must be a positive number of seconds.");

        if (to <= from)
            return [];

        // Buckets have a fixed size and start at "from" (not at clock boundaries), so the caller decides the grid.
        // I drop the last partial bucket, because the spec says equal-size buckets inside [from, to).
        // A half bucket next to full ones would look the same, but it is not, so I prefer to skip it.
        // I count in ticks (long) to avoid rounding problems, and a very wide range with a small bucket can't overflow an int.
        var sizeTicks = TimeSpan.FromSeconds(bucketSeconds).Ticks;
        var fromTicks = from.UtcTicks;
        var fullBuckets = (to.UtcTicks - fromTicks) / sizeTicks;
        if (fullBuckets == 0)
            return [];

        // This can't go past "to", so the sum can't overflow.
        var effectiveEndTicks = fromTicks + fullBuckets * sizeTicks;

        // I look at each reading once and compute its bucket number, instead of scanning all readings for every bucket.
        // Empty buckets never show up, so a huge sparse range costs nothing extra.
        // The range filter runs first on purpose: a reading before "from" would give a negative difference,
        // and integer division rounds that toward zero, which would wrongly put it in bucket 0.
        return acceptable
            .Where(r => r.Timestamp.UtcTicks >= fromTicks && r.Timestamp.UtcTicks < effectiveEndTicks)
            .GroupBy(r => (r.Timestamp.UtcTicks - fromTicks) / sizeTicks)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                // A group always has at least one reading. Empty buckets are never created (the task allows it):
                // they have no average, min or max, and zeros would be misleading.
                // A gap in the result just means "no good readings here".
                var values = g.Select(r => r.Value).ToList();
                return new AggregateBucketModel(
                    from + TimeSpan.FromTicks(g.Key * sizeTicks),
                    values.Count,
                    values.Sum() / values.Count,
                    values.Min(),
                    values.Max());
            })
            .ToList();
    }
}
