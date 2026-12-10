using System.Globalization;
using System.Text.Json;

namespace DT.SensorIngestion.Domain;

public readonly record struct LineParse(bool ParsedJson, Reading? Reading, string? Reason);

public static class ReadingParser
{
    public static LineParse Parse(string line)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(line);
        }
        catch (JsonException)
        {
            return new LineParse(false, null, "Malformed JSON.");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return new LineParse(true, null, "JSON value is not an object.");

            var root = document.RootElement;
            if (!TryString(root, "deviceId", out var deviceId))
                return new LineParse(true, null, "deviceId is missing or blank.");

            if (!TryString(root, "metric", out var metric))
                return new LineParse(true, null, "metric is missing or blank.");

            if (!root.TryGetProperty("ts", out var tsElement) || tsElement.ValueKind != JsonValueKind.String)
                return new LineParse(true, null, "ts is missing or not a string.");

            var tsText = tsElement.GetString() ?? "";
            if (!TryParseUtc(tsText, out var timestamp))
                return new LineParse(true, null, "ts is not an explicit UTC timestamp.");

            if (!root.TryGetProperty("value", out var valueElement)
                || valueElement.ValueKind != JsonValueKind.Number
                || !valueElement.TryGetDecimal(out var value))
            {
                return new LineParse(true, null, "value is missing or not a number.");
            }

            if (!root.TryGetProperty("seq", out var seqElement)
                || seqElement.ValueKind != JsonValueKind.Number
                || !seqElement.TryGetInt32(out var seq))
            {
                return new LineParse(true, null, "seq is missing or not an integer.");
            }

            return new LineParse(true, new Reading(deviceId, metric, timestamp, value, seq), null);
        }
    }

    public static bool TryParseUtc(string text, out DateTimeOffset timestamp)
    {
        timestamp = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var explicitUtc = text.EndsWith("Z", StringComparison.Ordinal) || text.EndsWith("+00:00", StringComparison.Ordinal);
        if (!explicitUtc)
            return false;

        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out timestamp))
            return false;

        return timestamp.Offset == TimeSpan.Zero;
    }

    private static bool TryString(JsonElement root, string name, out string value)
    {
        value = "";
        if (!root.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String)
            return false;

        var text = element.GetString();
        if (string.IsNullOrWhiteSpace(text))
            return false;

        value = text;
        return true;
    }
}
