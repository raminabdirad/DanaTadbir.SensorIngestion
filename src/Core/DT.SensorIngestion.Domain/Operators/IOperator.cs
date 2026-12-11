namespace DT.SensorIngestion.Domain.Operators;

/// <summary>
/// Extension point required by the task: a new operator is a new implementation
/// registered in <see cref="OperatorRegistry"/>, not an edit to the evaluation loop.
/// An operator is either an <see cref="IPointOperator"/> (judges one reading) or an
/// <see cref="ISeriesOperator"/> (scans an ordered series and returns episodes).
/// </summary>
public interface IOperator
{
    string Name { get; }
}
