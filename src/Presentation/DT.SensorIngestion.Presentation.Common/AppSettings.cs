using System.Text.Json;

namespace DT.SensorIngestion.Presentation.Common;

public sealed class AppSettings
{
    private const string FileName = "configRegistry.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public required DatabaseSettings Database { get; init; }

    public required CliSettings Cli { get; init; }

    public required ProcessingSettings Processing { get; init; }

    public required ApiSettings Api { get; init; }

    public static AppSettings Load()
    {
        var path = System.IO.Path.Combine(AppContext.BaseDirectory, FileName);
        return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options)
            ?? throw new InvalidOperationException($"'{path}' is empty.");
    }
}
