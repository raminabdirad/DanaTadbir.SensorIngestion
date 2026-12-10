namespace DT.SensorIngestion.Domain;

public static class OperatorSet
{
    public static IReadOnlyList<IOperator> Create() =>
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
