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
            // I reject bad rows here, before deduplication and evaluation, so an invalid or duplicate row can never be
            // counted as "unacceptable". Rejection is a data-quality problem. Unacceptable is a rule outcome.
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

        // I deduplicate in memory first, and the database primary key backs that up. The in-memory pass gives the report
        // an exact "duplicates removed" count. The key makes a re-run of the same file harmless even if this step was skipped.
        var stored = DeduplicationHelper.FirstWins(valid, out var removed);
        foreach (var reading in stored)
            _repo.TryInsertReading(reading);

        // I evaluate the whole deduplicated file in one go, then replace the stored rule results and alerts. Both are
        // derived data, so rewriting them from scratch on every run is simpler and safer than trying to merge with an
        // earlier run's output. It also keeps the idempotency promise: same input and rules give the same stored state.

        var evaluation = EvaluationEngine.Evaluate(stored, rules, _operators, alertCooldown);
        _repo.ReplaceRuleResults(evaluation.Evaluations);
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

        var acceptable = evaluation.Evaluations.Count(e => e.Acceptable);
        return new ProcessReportModel(
            lines.Count,
            parsed,
            stored.Count,
            removed,
            invalid,
            rules.Count,
            evaluation.RuleEvaluationsPerformed,
            acceptable,
            evaluation.Evaluations.Count - acceptable,
            evaluation.RuleViolations,
            evaluation.Alerts.Count);
    }

    static string Trim(string line, int maxLength) => line.Length <= maxLength ? line : line[..maxLength];

    static string Format(DateTimeOffset timestamp, string format) =>
        timestamp.ToUniversalTime().ToString(format, CultureInfo.InvariantCulture);
}