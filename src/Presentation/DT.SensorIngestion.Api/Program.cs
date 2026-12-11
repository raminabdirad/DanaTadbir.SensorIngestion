var settings = ConfigLoader.Load();
var api = settings.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSensorIngestion(settings);
builder.Services.AddSingleton<IProcessLogger, LoggerProcessLogger>();
builder.Services.AddSingleton<ProcessRunCoordinator>();
builder.Services.AddHostedService<StartupProcessingService>();
var app = builder.Build();

// POST, not GET, because it changes stored data (it inserts readings and replaces the rule results and alerts).
// A GET can be repeated by browsers, link previews and crawlers, and it should never change anything.
// There are no parameters on purpose. The folders come from configRegistry.json, so a caller can start a run
// but can't choose which files the server reads.
// The answer is the processing report as JSON. If a run is already going I return 409, and I don't queue another one.
app.MapPost(api.ProcessRoute, (ProcessRunCoordinator coordinator) =>
{
    try
    {
        var report = coordinator.TryRun();
        return report is null
            ? Results.Text("A processing run is already in progress.", api.ContentType, statusCode: StatusCodes.Status409Conflict)
            : Results.Json(report);
    }
    catch (Exception ex) when (ex is InvalidOperationException or JsonException or IOException)
    {
        // These are problems with the input folders or files (missing folder, no files, a broken or duplicate rule).
        // The message says what to fix. It is a server side problem, so I use 500 and not 400.
        return Results.Text(ex.Message, api.ContentType, statusCode: StatusCodes.Status500InternalServerError);
    }
});

// I read the query by hand, using the names from configRegistry.json, not model binding.
// This way the route and parameter names stay configurable.
// Only device and metric are required. from, to and bucketSeconds have defaults,
// so "/aggregate?device=...&metric=..." returns everything in 60 second buckets.
// A bad value gives a 400 with a short plain text message. For a small API like this
// I think that is more useful than a big problem-details body.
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

// All filters are optional, so a plain "/alerts" returns every stored alert.
// This endpoint only reads what the last run stored. It never calculates alerts again,
// so it is cheap and always matches what the CLI printed.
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
