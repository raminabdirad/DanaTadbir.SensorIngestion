using DT.SensorIngestion.Domain.Readings;
using DT.SensorIngestion.Domain.Rules;

namespace DT.SensorIngestion.Domain.Operators;

/// <summary>
/// Extension point required by the task: a new operator is a new implementation
/// registered in <see cref="OperatorFactory"/>, not an edit to the evaluation loop.
/// Point operators leave <see cref="EvaluateSeries"/> empty. Stateful operators
/// leave <see cref="EvaluatePoint"/> empty.
/// </summary>
public interface IOperator
{
    string Name { get; }

    bool IsStateful { get; }

    RuleViolationModel? EvaluatePoint(RuleEntity rule, ReadingEntity reading) => null;

    IEnumerable<SustainedEpisodeModel> EvaluateSeries(RuleEntity rule, IEnumerable<ReadingEntity> orderedSeries) =>
        [];
}