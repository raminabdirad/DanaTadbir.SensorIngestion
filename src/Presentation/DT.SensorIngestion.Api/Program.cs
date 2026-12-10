using System.Globalization;
using DT.SensorIngestion.Application.Aggregation;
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
        || !TryRequired(query, api.FromParameter, out var fromText, out error)
        || !TryRequired(query, api.ToParameter, out var toText, out error)
        || !TryRequired(query, api.BucketSecondsParameter, out var bucketText, out error))
        return BadRequest(error);

    if (!ReadingParser.TryParseUtc(fromText, out var from))
        return BadRequest($"'{fromText}' is not an explicit UTC timestamp.");

    if (!ReadingParser.TryParseUtc(toText, out var to))
        return BadRequest($"'{toText}' is not an explicit UTC timestamp.");

    if (!int.TryParse(bucketText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var bucketSeconds) || bucketSeconds <= 0)
        return BadRequest($"{api.BucketSecondsParameter} must be a positive integer.");

    // "Database:FilePath" is host configuration (environment variable, command line, or test host), not a request parameter.
    using var repo = new SqliteRepo(app.Configuration["Database:FilePath"] ?? settings.Database.FilePath);
    var buckets = new AggregateReadingsUseCase(repo).Execute(deviceId, metric, from, to, bucketSeconds);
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

    error = $"{name} is required.";
    return false;
}

namespace DT.SensorIngestion.Api {
public partial class Program;
}
