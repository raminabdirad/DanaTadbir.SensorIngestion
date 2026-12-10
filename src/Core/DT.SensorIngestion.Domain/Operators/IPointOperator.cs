namespace DT.SensorIngestion.Domain.Operators;

/// <summary>Stateless operator. Judges a single reading and returns a violation, or null when the reading passes.</summary>
public interface IPointOperator : IOperator
{
    RuleViolationModel? EvaluatePoint(RuleEntity rule, ReadingEntity reading);
}
