namespace DT.SensorIngestion.Domain;

public static class RuleApplicability
{
    public static bool Applies(Rule rule, Reading reading) =>
        rule.Enabled
        && string.Equals(rule.Metric, reading.Metric, StringComparison.Ordinal)
        && (rule.DeviceId is null || string.Equals(rule.DeviceId, reading.DeviceId, StringComparison.Ordinal));

    public static bool AppliesToSeries(Rule rule, string deviceId, string metric) =>
        rule.Enabled
        && string.Equals(rule.Metric, metric, StringComparison.Ordinal)
        && (rule.DeviceId is null || string.Equals(rule.DeviceId, deviceId, StringComparison.Ordinal));
}
