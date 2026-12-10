var settings = ConfigLoader.Load();
var api = settings.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSensorIngestion(settings);
var app = builder.Build();

// I read parameters from the raw query by the names in configRegistry.json, and not through model binding, so the
// route and parameter names stay configurable. Only device and metric are required. from, to and bucketSeconds have
// defaults, so a bare "/aggregate?device=...&metric=..." returns everything in 60 second buckets.
// A bad value gets a 400 with a plain text message, because I think a clear message helps a caller more than a
// generic problem-details body for an API this small.
app.MapGet(api.AggregateRoute, (HttpRequest request, AggregateReadingsUseCase aggregate) =>
{
    var query = request.Query;
    if (!TryRequired(query, api.DeviceParameter, out var deviceId, out var error)
        || !TryRequired(query, api.MetricParameter, out var metric, out error)
        || !TryOptionalUtc(query, api.FromParameter, out var from, out error)
        || !TryOptionalUtc(query, api.ToParameter, out var to, out error))
        return BadRequest(error);

    var bucketSeconds = api.DefaultBucketSeconds;
    var bucketText = query[api.BucketSecondsParameter].ToString().Trim();
    if (bucketText.Length > 0
        && (!int.TryParse(bucketText, NumberStyles.Integer, CultureInfo.InvariantCulture, out bucketSeconds) || bucketSeconds <= 0))
        return BadRequest($"{api.BucketSecondsParameter} must be a positive integer.");

    var buckets = aggregate.Execute(deviceId, metric, from, to, bucketSeconds);
    return Results.Json(buckets.Select(bucket => new
    {
        start = bucket.BucketStart,
        count = bucket.Count,
        average = bucket.Average,
        min = bucket.Min,
        max = bucket.Max
    }));
});

// Every filter here is optional, so "/alerts" with no query string returns all stored alerts.
// I only read the alerts that the last processing run stored. This endpoint never recomputes them, so it is cheap
// and always agrees with what the CLI reported.
app.MapGet(api.AlertsRoute, (HttpRequest request, ReadAlertsUseCase readAlerts) =>
{
    var query = request.Query;
    if (!TryOptionalUtc(query, api.FromParameter, out var from, out var error)
        || !TryOptionalUtc(query, api.ToParameter, out var to, out error))
        return BadRequest(error);

    var alerts = readAlerts.Execute(
        Optional(query, api.DeviceParameter),
        Optional(query, api.MetricParameter),
        Optional(query, api.RuleParameter),
        from,
        to);
    return Results.Json(alerts.Select(alert => new
    {
        ruleId = alert.RuleId,
        deviceId = alert.DeviceId,
        metric = alert.Metric,
        startTs = alert.StartTs,
        endTs = alert.EndTs,
        peak = alert.Peak
    }));
});

app.Run();

string? Optional(IQueryCollection query, string name)
{
    var value = query[name].ToString().Trim();
    return value.Length == 0 ? null : value;
}

IResult BadRequest(string message) =>
    Results.Text(message, api.ContentType, statusCode: StatusCodes.Status400BadRequest);

bool TryRequired(IQueryCollection query, string name, out string value, out string error)
{
    value = query[name].ToString().Trim();
    if (value.Length > 0)
    {
        error = "";
        return true;
    }

    error = $"{name} is required.";
    return false;
}

bool TryOptionalUtc(IQueryCollection query, string name, out DateTimeOffset? value, out string error)
{
    value = null;
    error = "";
    var text = query[name].ToString().Trim();
    if (text.Length == 0)
        return true;

    if (!ReadingParser.TryParseUtc(text, out var parsed))
    {
        error = $"'{text}' is not an explicit UTC timestamp.";
        return false;
    }

    value = parsed;
    return true;
}

namespace DT.SensorIngestion.Api {
public partial class Program;
}
