namespace DT.SensorIngestion.Domain.Operators;

// All operators are listed here, not inside the engine. To add one: write the class, add one line here, done.
// I used a plain list and not assembly scanning. It is easy to read and debug, and no reflection magic.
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
