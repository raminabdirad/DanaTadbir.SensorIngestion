using System.Globalization;
using DT.SensorIngestion.Domain.Readings;
using DT.SensorIngestion.Domain.Rules;

namespace DT.SensorIngestion.Domain.Operators;

public sealed class GreaterThanOperator : IOperator
{
    public string Name => "GreaterThan";
    public bool IsStateful => false;

    public RuleViolationModel? EvaluatePoint(RuleEntity rule, ReadingEntity reading)
    {
        var threshold = RequireThreshold(rule);
        return reading.Value > threshold
            ? new RuleViolationModel(rule.Id, $"Value {Format(reading.Value)} is greater than {Format(threshold)}.")
            : null;
    }

    private static decimal RequireThreshold(RuleEntity rule) =>
        rule.Threshold ?? throw new InvalidOperationException($"Rule '{rule.Id}' requires threshold.");

    internal static string Format(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}

public sealed class GreaterThanOrEqualOperator : IOperator
{
    public string Name => "GreaterThanOrEqual";
    public bool IsStateful => false;

    public RuleViolationModel? EvaluatePoint(RuleEntity rule, ReadingEntity reading)
    {
        var threshold = rule.Threshold ?? throw new InvalidOperationException($"Rule '{rule.Id}' requires threshold.");
        return reading.Value >= threshold
            ? new RuleViolationModel(rule.Id, $"Value {GreaterThanOperator.Format(reading.Value)} is greater than or equal to {GreaterThanOperator.Format(threshold)}.")
            : null;
    }
}

public sealed class LessThanOperator : IOperator
{
    public string Name => "LessThan";
    public bool IsStateful => false;

    public RuleViolationModel? EvaluatePoint(RuleEntity rule, ReadingEntity reading)
    {
        var threshold = rule.Threshold ?? throw new InvalidOperationException($"Rule '{rule.Id}' requires threshold.");
        return reading.Value < threshold
            ? new RuleViolationModel(rule.Id, $"Value {GreaterThanOperator.Format(reading.Value)} is less than {GreaterThanOperator.Format(threshold)}.")
            : null;
    }
}

public sealed class LessThanOrEqualOperator : IOperator
{
    public string Name => "LessThanOrEqual";
    public bool IsStateful => false;

    public RuleViolationModel? EvaluatePoint(RuleEntity rule, ReadingEntity reading)
    {
        var threshold = rule.Threshold ?? throw new InvalidOperationException($"Rule '{rule.Id}' requires threshold.");
        return reading.Value <= threshold
            ? new RuleViolationModel(rule.Id, $"Value {GreaterThanOperator.Format(reading.Value)} is less than or equal to {GreaterThanOperator.Format(threshold)}.")
            : null;
    }
}

public sealed class EqualOperator : IOperator
{
    public string Name => "Equal";
    public bool IsStateful => false;

    public RuleViolationModel? EvaluatePoint(RuleEntity rule, ReadingEntity reading)
    {
        var threshold = rule.Threshold ?? throw new InvalidOperationException($"Rule '{rule.Id}' requires threshold.");
        return reading.Value == threshold
            ? new RuleViolationModel(rule.Id, $"Value {GreaterThanOperator.Format(reading.Value)} is equal to {GreaterThanOperator.Format(threshold)}.")
            : null;
    }
}

public sealed class BetweenOperator : IOperator
{
    public string Name => "Between";
    public bool IsStateful => false;

    public RuleViolationModel? EvaluatePoint(RuleEntity rule, ReadingEntity reading)
    {
        if (rule.Min is null || rule.Max is null)
            throw new InvalidOperationException($"Rule '{rule.Id}' requires min and max.");

        if (reading.Value >= rule.Min.Value && reading.Value <= rule.Max.Value)
        {
            return new RuleViolationModel(
                rule.Id,
                $"Value {GreaterThanOperator.Format(reading.Value)} is between {GreaterThanOperator.Format(rule.Min.Value)} and {GreaterThanOperator.Format(rule.Max.Value)} inclusive.");
        }

        return null;
    }
}
