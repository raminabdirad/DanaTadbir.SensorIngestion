using System.Collections.Generic;

namespace DT.SensorIngestion.Domain.Operators;

/// <summary>Stateful operator. Scans one (device, metric) series, ordered by event time, and returns the episodes it found.</summary>
public interface ISeriesOperator : IOperator
{
    IEnumerable<SustainedEpisodeModel> EvaluateSeries(RuleEntity rule, IEnumerable<ReadingEntity> orderedSeries);
}
