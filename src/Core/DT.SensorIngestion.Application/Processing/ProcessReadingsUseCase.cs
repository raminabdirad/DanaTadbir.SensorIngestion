namespace DT.SensorIngestion.Application.Processing;

public sealed class ProcessReadingsUseCase
{
    readonly ISensorRepo _repo;
    readonly IEnumerable<IOperator> _operators;
    readonly IProcessLogger _logger;

    public ProcessReadingsUseCase(ISensorRepo repo, IEnumerable<IOperator> operators, IProcessLogger logger)
    {
        _repo = repo;
        _operators = operators;
        _logger = logger;
    }

    public ProcessReportModel Execute(IReadingSource source, IList<RuleEntity> rules, TimeSpan alertCooldown, ProcessLogConfig cfg)
    {
        var lines = source.ReadLines();
        var parsed = 0;
        var invalid = 0;
        var valid = new List<ReadingEntity>();

        foreach (var line in lines)
        {
            var result = ReadingParser.Parse(line);
            if (!result.ParsedJson || result.Reading is null)
            {
                invalid++;
                _logger.Warning($"rejected: {result.Reason} line={Trim(line, cfg.RejectedLineMaxLength)}");
                if (result.ParsedJson)
                    parsed++;
                continue;
            }

            parsed++;
            valid.Add(result.Reading);
        }

        var stored = DeduplicationHelper.FirstWins(valid, out var removed);
        foreach (var reading in stored)
            _repo.TryInsertReading(reading);

        var evaluation = EvaluationEngine.Evaluate(stored, rules, _operators, alertCooldown);
        _repo.ReplaceRuleResults(evaluation.Evaluations, evaluation.AcceptableReadings, evaluation.UnacceptableReadings);
        _repo.ReplaceAlerts(evaluation.Alerts);

        foreach (var episode in evaluation.QualifyingEpisodes)
        {
            _logger.Information(
                $"sustained episode rule={episode.RuleId} device={episode.DeviceId} metric={episode.Metric} " +
                $"start={Format(episode.StartTs, cfg.TimestampFormat)} end={Format(episode.EndTs, cfg.TimestampFormat)} " +
                $"peak={episode.Peak.ToString(CultureInfo.InvariantCulture)}");
        }

        foreach (var alert in evaluation.Alerts)
        {
            _logger.Information(
                $"alert raised rule={alert.RuleId} device={alert.DeviceId} metric={alert.Metric} " +
                $"start={Format(alert.StartTs, cfg.TimestampFormat)} end={Format(alert.EndTs, cfg.TimestampFormat)} " +
                $"peak={alert.Peak.ToString(CultureInfo.InvariantCulture)}");
        }

        return new ProcessReportModel(
            lines.Count,
            parsed,
            stored.Count,
            removed,
            invalid,
            rules.Count,
            evaluation.RuleEvaluationsPerformed,
            evaluation.AcceptableReadings.Count,
            evaluation.UnacceptableReadings.Count,
            evaluation.RuleViolations,
            evaluation.Alerts.Count);
    }

    static string Trim(string line, int maxLength) => line.Length <= maxLength ? line : line[..maxLength];

    static string Format(DateTimeOffset timestamp, string format) =>
        timestamp.ToUniversalTime().ToString(format, CultureInfo.InvariantCulture);
}
