using System.Globalization;
using DT.SensorIngestion.Application;
using DT.SensorIngestion.Domain;
using DT.SensorIngestion.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var defaultDatabase = DefaultDatabasePath(app.Environment);

app.MapGet("/aggregate", (HttpRequest request) =>
{
    var query = request.Query;
    if (!TryRequired(query, "device", out var deviceId, out var error)
        || !TryRequired(query, "metric", out var metric, out error)
        || !TryRequired(query, "from", out var fromText, out error)
        || !TryRequired(query, "to", out var toText, out error)
        || !TryRequired(query, "bucketSeconds", out var bucketText, out error))
        return Results.Text(error, "text/plain", statusCode: StatusCodes.Status400BadRequest);

    if (!ReadingParser.TryParseUtc(fromText, out var from))
        return Results.Text($"'{fromText}' is not an explicit UTC timestamp.", "text/plain", statusCode: StatusCodes.Status400BadRequest);

    if (!ReadingParser.TryParseUtc(toText, out var to))
        return Results.Text($"'{toText}' is not an explicit UTC timestamp.", "text/plain", statusCode: StatusCodes.Status400BadRequest);

    if (!int.TryParse(bucketText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var bucketSeconds) || bucketSeconds <= 0)
        return Results.Text("bucketSeconds must be a positive integer.", "text/plain", statusCode: StatusCodes.Status400BadRequest);

    var databasePath = query["db"].ToString().Trim();
    if (databasePath.Length == 0)
        databasePath = defaultDatabase;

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

static bool TryRequired(IQueryCollection query, string name, out string value, out string error)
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

static string DefaultDatabasePath(IWebHostEnvironment environment)
{
    foreach (var start in new[] { environment.ContentRootPath, Directory.GetCurrentDirectory() })
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DanaTadbir.SensorIngestion.sln")))
                return Path.Combine(dir.FullName, "data", "sensor.db");

            dir = dir.Parent;
        }
    }

    return "data/sensor.db";
}

public partial class Program;
