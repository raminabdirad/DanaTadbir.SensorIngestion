namespace DT.SensorIngestion.Domain.Operators;

public interface ISeriesOperator : IOperator
{
    IEnumerable<SustainedEpisodeModel> EvaluateSeries(RuleEntity rule, IEnumerable<ReadingEntity> orderedSeries);
}
