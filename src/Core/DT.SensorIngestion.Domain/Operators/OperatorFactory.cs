namespace DT.SensorIngestion.Domain.Operators;

public static class OperatorFactory
{
    public static IEnumerable<IOperator> Create() =>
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
