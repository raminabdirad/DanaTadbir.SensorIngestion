namespace DT.SensorIngestion.Application.Alerts;

public sealed class ReadAlertsUseCase
{
    private readonly ISensorRepo _repo;

    public ReadAlertsUseCase(ISensorRepo repo)
    {
        _repo = repo;
    }

    /// <summary>
    /// Stored alerts. A blank filter is ignored. <paramref name="from"/> and <paramref name="to"/> select alerts
    /// whose start is in <c>[from, to)</c>.
    /// </summary>
    // I filter in memory, not in SQL. The alerts table is small (the cooldown keeps it small),
    // and this way the filter rules stay in the application layer and not in the repo.
    public IList<AlertEntity> Execute(string? deviceId, string? metric, string? ruleId, DateTimeOffset? from, DateTimeOffset? to) =>
        _repo.GetAlerts()
            .Where(alert => Matches(deviceId, alert.DeviceId)
                && Matches(metric, alert.Metric)
                && Matches(ruleId, alert.RuleId)
                && (from is null || alert.StartTs >= from)
                && (to is null || alert.StartTs < to))
            .ToList();

    private static bool Matches(string? wanted, string actual) =>
        string.IsNullOrWhiteSpace(wanted) || actual == wanted;
}
