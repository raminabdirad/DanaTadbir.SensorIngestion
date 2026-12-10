using System.Globalization;
using DT.SensorIngestion.Application.Aggregation;
using DT.SensorIngestion.Domain.Readings;
using DT.SensorIngestion.Infrastructure.Storage;
using DT.SensorIngestion.Presentation.Common;

var settings = AppSettings.Load();
var api = settings.Api;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet(api.AggregateRoute, (HttpRequest request) =>
{
    var query = request.Query;
    if (!TryRequired(query, api.DeviceParameter, out var deviceId, out var error)
        || !TryRequired(query, api.MetricParameter, out var metric, out error)
        || !TryRequired(query, api.FromParameter, out var fromText, out error)
        || !TryRequired(query, api.ToParameter, out var toText, out error)
        || !TryRequired(query, api.BucketSecondsParameter, out var bucketText, out error))
        return BadRequest(error);

    if (!ReadingParser.TryParseUtc(fromText, out var from))
        return BadRequest(string.Format(api.InvalidTimestampMessage, fromText));

    if (!ReadingParser.TryParseUtc(toText, out var to))
        return BadRequest(string.Format(api.InvalidTimestampMessage, toText));

    if (!int.TryParse(bucketText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var bucketSeconds) || bucketSeconds <= 0)
        return BadRequest(string.Format(api.InvalidBucketSecondsMessage, api.BucketSecondsParameter));

    var databasePath = settings.Database.ResolvePath(query[api.DatabaseParameter].ToString().Trim());

    using var store = new SqliteStore(databasePath);
    var buckets = new AggregateReadingsUseCase(store).Execute(deviceId, metric, from, to, bucketSeconds);
    return Results.Json(buckets.Select(bucket => new
    {
        start = bucket.BucketStart,
        count = bucket.Count,
        average = bucket.Average,
        min = bucket.Min,
        max = bucket.Max
    }));
});

app.Run();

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

    error = string.Format(api.RequiredMessage, name);
    return false;
}

namespace DT.SensorIngestion.Api {
public partial class Program;
}
