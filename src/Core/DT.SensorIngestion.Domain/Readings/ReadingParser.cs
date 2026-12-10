namespace DT.SensorIngestion.Domain.Readings;

// I keep "the JSON was well formed" separate from "the reading is valid" on purpose. The processing report counts a
// row with valid JSON but bad content (e.g. value: null) as parsed and also as invalid. A row that is not even JSON
// is neither. One boolean cannot express all three outcomes, so I return the flag, the reading and the reason.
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
            if (!TryString(root, "deviceId", out var deviceId))
                return new(true, null, "deviceId is missing or blank.");

            if (!TryString(root, "metric", out var metric))
                return new(true, null, "metric is missing or blank.");

            if (!root.TryGetProperty("ts", out var tsElement) || tsElement.ValueKind != JsonValueKind.String)
                return new(true, null, "ts is missing or not a string.");

            var tsText = tsElement.GetString() ?? "";
            if (!TryParseUtc(tsText, out var timestamp))
                return new(true, null, "ts is not an explicit UTC timestamp.");

            if (!root.TryGetProperty("value", out var valueElement)
                || valueElement.ValueKind != JsonValueKind.Number
                || !valueElement.TryGetDecimal(out var value)) // I read decimal, not double, so a threshold comparison like "> 80" has no floating point surprises.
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

        // I require an explicit UTC marker instead of accepting any parseable date. A timestamp with no offset would be
        // read in the machine's local zone, and the same file could then produce different alerts on different hosts.
        var explicitUtc = text.EndsWith("Z", StringComparison.Ordinal) || text.EndsWith("+00:00", StringComparison.Ordinal);
        if (!explicitUtc)
            return false;

        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out timestamp))
            return false;

        return timestamp.Offset == TimeSpan.Zero;
    }

    static bool TryString(JsonElement root, string name, out string value)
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