namespace DT.SensorIngestion.Domain.Rules;

public static class RuleApplicabilityHelper
{
    public static bool CanBeApplied(RuleEntity rule, ReadingEntity reading) =>
        rule.Enabled
        && string.Equals(rule.Metric, reading.Metric, StringComparison.Ordinal)
        && (rule.DeviceId is null || string.Equals(rule.DeviceId, reading.DeviceId, StringComparison.Ordinal));

    // I added this overload for the series pass, where I only have a (device, metric) pair and no single reading.
    // Both overloads follow one rule: enabled, same metric, and either no deviceId (applies to every device) or an equal one.
    public static bool CanBeApplied(RuleEntity rule, string deviceId, string metric) =>
        rule.Enabled
        && string.Equals(rule.Metric, metric, StringComparison.Ordinal)
        && (rule.DeviceId is null || string.Equals(rule.DeviceId, deviceId, StringComparison.Ordinal));
}