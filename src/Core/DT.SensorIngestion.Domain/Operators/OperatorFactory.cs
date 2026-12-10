namespace DT.SensorIngestion.Domain.Operators;

// I keep the list of operators in one place and not in the engine. Adding an operator means writing the class and adding
// one line here, and nothing in the evaluation code has to change. I chose an explicit list over assembly scanning
// because it is easy to read, easy to debug, and there is no reflection to go wrong.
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
