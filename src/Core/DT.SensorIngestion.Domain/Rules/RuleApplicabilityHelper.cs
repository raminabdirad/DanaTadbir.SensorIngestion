using DT.SensorIngestion.Domain.Readings;

namespace DT.SensorIngestion.Domain.Rules;

public static class RuleApplicabilityHelper
{
    public static bool CanBeApplied(RuleEntity rule, ReadingEntity reading) =>
        rule.Enabled
        && string.Equals(rule.Metric, reading.Metric, StringComparison.Ordinal)
        && (rule.DeviceId is null || string.Equals(rule.DeviceId, reading.DeviceId, StringComparison.Ordinal));

    public static bool CanBeApplied(RuleEntity rule, string deviceId, string metric) =>
        rule.Enabled
        && string.Equals(rule.Metric, metric, StringComparison.Ordinal)
        && (rule.DeviceId is null || string.Equals(rule.DeviceId, deviceId, StringComparison.Ordinal));
}