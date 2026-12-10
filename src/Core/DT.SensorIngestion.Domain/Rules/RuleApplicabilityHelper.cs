using DT.SensorIngestion.Domain.Readings;

namespace DT.SensorIngestion.Domain.Rules;

public static class RuleApplicability
{
    public static bool CanBeApplied(Rule rule, Reading reading) =>
        rule.Enabled
        && string.Equals(rule.Metric, reading.Metric, StringComparison.Ordinal)
        && (rule.DeviceId is null || string.Equals(rule.DeviceId, reading.DeviceId, StringComparison.Ordinal));

    public static bool CanBeApplied(Rule rule, string deviceId, string metric) =>
        rule.Enabled
        && string.Equals(rule.Metric, metric, StringComparison.Ordinal)
        && (rule.DeviceId is null || string.Equals(rule.DeviceId, deviceId, StringComparison.Ordinal));
}