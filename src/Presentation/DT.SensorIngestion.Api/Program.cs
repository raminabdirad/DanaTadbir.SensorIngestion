using System.Globalization;
using DT.SensorIngestion.Application.Aggregation;
using DT.SensorIngestion.Application.Alerts;
using DT.SensorIngestion.Domain.Aggregation;
using DT.SensorIngestion.Domain.Readings;
using DT.SensorIngestion.Infrastructure.Repo;
using DT.SensorIngestion.Presentation.Common;

var settings = ConfigLoader.Load();
var api = settings.Api;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet(api.AggregateRoute, (HttpRequest request) =>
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

    using var repo = OpenRepo();
    var buckets = new AggregateReadingsUseCase(repo, new TimeBucketAggregator()).Execute(deviceId, metric, from, to, bucketSeconds);
    return Results.Json(buckets.Select(bucket => new
    {
        start = bucket.BucketStart,
        count = bucket.Count,
        average = bucket.Average,
        min = bucket.Min,
        max = bucket.Max
    }));
});

app.MapGet(api.AlertsRoute, (HttpRequest request) =>
{
    var query = request.Query;
    if (!TryOptionalUtc(query, api.FromParameter, out var from, out var error)
        || !TryOptionalUtc(query, api.ToParameter, out var to, out error))
        return BadRequest(error);

    using var repo = OpenRepo();
    var alerts = new ReadAlertsUseCase(repo).Execute(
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

// "Database:FilePath" is host configuration (environment variable, command line, or test host), not a request parameter.
SqliteRepo OpenRepo() => new(app.Configuration["Database:FilePath"] ?? settings.Database.FilePath);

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
