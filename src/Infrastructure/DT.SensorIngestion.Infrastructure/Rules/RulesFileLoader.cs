namespace DT.SensorIngestion.Infrastructure.Rules;

public static class RulesFileLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static IList<RuleEntity> Load(string path)
    {
        var json = File.ReadAllText(path);
        var items = JsonSerializer.Deserialize<List<RuleDto>>(json, Options)
            ?? throw new InvalidOperationException($"Rules file '{path}' did not contain a JSON array.");

        return items.Select(Map).ToList();
    }

    // I check the required fields here, at load time, and fail with the rule's id in the message. A broken rule file
    // should stop the run immediately, not surface later as a confusing error halfway through evaluation.
    // The DTO below stays private because it only exists to match the file's JSON. The rest of the code uses RuleEntity.
    private static RuleEntity Map(RuleDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Id))
            throw new InvalidOperationException("Every rule requires an id.");
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException($"Rule '{dto.Id}' requires a name.");
        if (string.IsNullOrWhiteSpace(dto.Metric))
            throw new InvalidOperationException($"Rule '{dto.Id}' requires a metric.");
        if (string.IsNullOrWhiteSpace(dto.Operator))
            throw new InvalidOperationException($"Rule '{dto.Id}' requires an operator.");

        return new RuleEntity(
            dto.Id,
            dto.Name,
            dto.Enabled,
            dto.Metric,
            string.IsNullOrWhiteSpace(dto.DeviceId) ? null : dto.DeviceId,
            dto.Operator,
            dto.Threshold,
            dto.Min,
            dto.Max,
            dto.DurationSeconds);
    }

    private sealed class RuleDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public bool Enabled { get; set; }
        public string? Metric { get; set; }
        public string? DeviceId { get; set; }
        public string? Operator { get; set; }
        public decimal? Threshold { get; set; }
        public decimal? Min { get; set; }
        public decimal? Max { get; set; }
        public int? DurationSeconds { get; set; }
    }
}
