using System.Collections.Generic;

namespace DT.SensorIngestion.Domain.Operators;

// all operators are listed here, not inside the engine.
// for adding a new one: write the class, add one line here, done.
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