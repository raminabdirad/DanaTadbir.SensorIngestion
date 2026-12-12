using System;

namespace DT.SensorIngestion.Domain.Rules;

public static class RuleApplicabilityHelper
{
    public static bool CanBeApplied(RuleEntity rule, ReadingEntity reading) =>
        rule.Enabled
        && string.Equals(rule.Metric, reading.Metric, StringComparison.Ordinal)
        && (rule.DeviceId is null || string.Equals(rule.DeviceId, reading.DeviceId, StringComparison.Ordinal));

    // I added this overload for the series pass, where I have a (device, metric) pair and no single reading.
    // Both overloads use the same rule: enabled, same metric, and no deviceId (all devices) or the same deviceId.
    public static bool CanBeApplied(RuleEntity rule, string deviceId, string metric) =>
        rule.Enabled
        && string.Equals(rule.Metric, metric, StringComparison.Ordinal)
        && (rule.DeviceId is null || string.Equals(rule.DeviceId, deviceId, StringComparison.Ordinal));
}