using DT.SensorIngestion.Domain.Readings;
using DT.SensorIngestion.Domain.Rules;

namespace DT.SensorIngestion.Domain.Operators;

/// <summary>
/// Extension point required by the task: a new operator is a new implementation
/// registered in <see cref="OperatorSet"/>, not an edit to the evaluation loop.
/// Point operators leave <see cref="EvaluateSeries"/> empty. Stateful operators
/// leave <see cref="EvaluatePoint"/> empty.
/// </summary>
public interface IOperator
{
    string Name { get; }

    bool IsStateful { get; }

    RuleViolation? EvaluatePoint(Rule rule, Reading reading) => null;

    IEnumerable<SustainedEpisode> EvaluateSeries(Rule rule, IEnumerable<Reading> orderedSeries) =>
        [];
}