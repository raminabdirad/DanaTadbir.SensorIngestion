using System;

namespace DT.SensorIngestion.Domain.Readings;

// this model is for making "is it JSON?" and "is it a good reading?" distinct states
public readonly record struct LineParseModel(bool ParsedJson, ReadingEntity? Reading, string? Reason);

public static class ReadingParser
{
    public static LineParseModel Parse(string line)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(line);
        }
        catch (JsonException)
        {
                return new(false, null, "Malformed JSON.");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return new(true, null, "JSON value is not an object.");

            var root = document.RootElement;
            if (!TryGetRequiredString(root, "deviceId", out var deviceId))
                return new(true, null, "deviceId is missing or blank.");

            if (!TryGetRequiredString(root, "metric", out var metric))
                return new(true, null, "metric is missing or blank.");

            if (!root.TryGetProperty("ts", out var tsElement) || tsElement.ValueKind != JsonValueKind.String)
                return new(true, null, "ts is missing or not a string.");

            var tsText = tsElement.GetString() ?? "";
            if (!TryParseUtc(tsText, out var timestamp))
                return new(true, null, "ts is not an explicit UTC timestamp.");

            if (!root.TryGetProperty("value", out var valueElement)
                || valueElement.ValueKind != JsonValueKind.Number
                || !valueElement.TryGetDecimal(out var value)) // decimal, not double. I don't want float surprises when we compare with a threshold.
            {
                return new(true, null, "value is missing or not a number.");
            }

            if (!root.TryGetProperty("seq", out var seqElement)
                || seqElement.ValueKind != JsonValueKind.Number
                || !seqElement.TryGetInt32(out var seq))
            {
                return new(true, null, "seq is missing or not an integer.");
            }

            return new(true, new(deviceId, metric, timestamp, value, seq), null);
        }
    }

    public static bool TryParseUtc(string text, out DateTimeOffset timestamp)
    {
        timestamp = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        // the time in the readings file must be UTC (Z or +00:00).
        var explicitUtc = text.EndsWith("Z", StringComparison.Ordinal) || text.EndsWith("+00:00", StringComparison.Ordinal);
        if (!explicitUtc)
            return false;

        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out timestamp))
            return false;

        return timestamp.Offset == TimeSpan.Zero;
    }

    // this helper method reads a property that must be a non-blank JSON string.
    static bool TryGetRequiredString(JsonElement parent, string name, out string value)
    {
        value = "";
        if (!parent.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String)
            return false;

        var text = element.GetString();
        if (string.IsNullOrWhiteSpace(text))
            return false;

        value = text;
        return true;
    }
}