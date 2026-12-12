namespace DT.SensorIngestion.Domain.Operators;

public interface IPointOperator : IOperator
{
    RuleViolationModel? EvaluatePoint(RuleEntity rule, ReadingEntity reading);
}
