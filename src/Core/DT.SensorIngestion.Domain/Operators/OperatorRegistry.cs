namespace DT.SensorIngestion.Domain.Operators;

public static class OperatorRegistry
{
    public static IEnumerable<IOperator> GetAll() =>
    [
        new GreaterThanOperator(),
        new GreaterThanOrEqualOperator(),
        new LessThanOperator(),
        new LessThanOrEqualOperator(),
        new EqualOperator(),
        new BetweenOperator(),
        new SustainedAboveOperator()
    ];
}
