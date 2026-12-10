namespace DT.SensorIngestion.Infrastructure.Repo;

public sealed class SqliteRepo : ISensorRepo, IDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteRepo(string databasePath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(databasePath));
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        _connection = new SqliteConnection($"Data Source={databasePath}");
        _connection.Open();
        EnsureSchema();
    }

    // I use INSERT OR IGNORE against the primary key (device_id, metric, ts, seq) so a re-run of the same file cannot add
    // a second copy of a reading. The return value tells the caller whether the row was new.
    public bool TryInsertReading(ReadingEntity reading)
    {
        using var command = _connection.CreateCommand();
        command.CommandText =
            """
            INSERT OR IGNORE INTO readings (device_id, metric, ts, seq, value)
            VALUES ($device, $metric, $ts, $seq, $value);
            """;
        BindReading(command, reading);
        return command.ExecuteNonQuery() == 1;
    }

    // I delete and rewrite inside one transaction. Rule results and alerts depend on the current rules and file, so
    // merging them with an older run could leave stale rows behind. With a transaction, a failure halfway through
    // rolls back, and a reader never sees a half-written table.
    public void ReplaceRuleResults(IEnumerable<ReadingEvaluationModel> evaluations)
    {
        using var transaction = _connection.BeginTransaction();
        using (var delete = _connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM rule_results;";
            delete.ExecuteNonQuery();
        }

        foreach (var evaluation in evaluations)
        {
            using var insert = _connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText =
                """
                INSERT INTO rule_results (device_id, metric, ts, seq, acceptable, reasons_json)
                VALUES ($device, $metric, $ts, $seq, $acceptable, $reasons);
                """;
            BindReading(insert, evaluation.Reading);
            insert.Parameters.AddWithValue("$acceptable", evaluation.Acceptable ? 1 : 0);
            insert.Parameters.AddWithValue("$reasons", JsonSerializer.Serialize(evaluation.Violations));
            insert.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public void ReplaceAlerts(IEnumerable<AlertEntity> alerts)
    {
        using var transaction = _connection.BeginTransaction();
        using (var delete = _connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM alerts;";
            delete.ExecuteNonQuery();
        }

        foreach (var alert in alerts)
        {
            using var insert = _connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText =
                """
                INSERT INTO alerts (rule_id, device_id, metric, start_ts, end_ts, peak)
                VALUES ($rule, $device, $metric, $start, $end, $peak);
                """;
            insert.Parameters.AddWithValue("$rule", alert.RuleId);
            insert.Parameters.AddWithValue("$device", alert.DeviceId);
            insert.Parameters.AddWithValue("$metric", alert.Metric);
            insert.Parameters.AddWithValue("$start", Format(alert.StartTs));
            insert.Parameters.AddWithValue("$end", Format(alert.EndTs));
            insert.Parameters.AddWithValue("$peak", alert.Peak.ToString(CultureInfo.InvariantCulture));
            insert.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    // I join readings to rule_results and keep only acceptable ones, so unacceptable readings never reach aggregation.
    // The range is [from, to), as the task states. ts is a fixed-width text value, so comparing the strings orders
    // the rows the same way event time does.
    public IList<ReadingEntity> GetAcceptableReadings(string deviceId, string metric, DateTimeOffset from, DateTimeOffset to)
    {
        using var command = _connection.CreateCommand();
        command.CommandText =
            """
            SELECT r.device_id, r.metric, r.ts, r.seq, r.value
            FROM readings r
            INNER JOIN rule_results q
              ON q.device_id = r.device_id AND q.metric = r.metric AND q.ts = r.ts AND q.seq = r.seq
            WHERE q.acceptable = 1
              AND r.device_id = $device
              AND r.metric = $metric
              AND r.ts >= $from
              AND r.ts < $to
            ORDER BY r.ts, r.seq;
            """;
        command.Parameters.AddWithValue("$device", deviceId);
        command.Parameters.AddWithValue("$metric", metric);
        command.Parameters.AddWithValue("$from", Format(from));
        command.Parameters.AddWithValue("$to", Format(to));

        var readings = new List<ReadingEntity>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            readings.Add(new ReadingEntity(
                reader.GetString(0),
                reader.GetString(1),
                Parse(reader.GetString(2)),
                decimal.Parse(reader.GetString(4), CultureInfo.InvariantCulture),
                reader.GetInt32(3)));
        }

        return readings;
    }

    public IList<AlertEntity> GetAlerts()
    {
        using var command = _connection.CreateCommand();
        command.CommandText =
            """
            SELECT rule_id, device_id, metric, start_ts, end_ts, peak
            FROM alerts
            ORDER BY start_ts, rule_id;
            """;

        var alerts = new List<AlertEntity>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            alerts.Add(new AlertEntity(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                Parse(reader.GetString(3)),
                Parse(reader.GetString(4)),
                decimal.Parse(reader.GetString(5), CultureInfo.InvariantCulture)));
        }

        return alerts;
    }

    public int CountReadings() => Scalar("SELECT COUNT(*) FROM readings;");

    public int CountAlerts() => Scalar("SELECT COUNT(*) FROM alerts;");

    // I clear the connection pool as well as closing the connection. Without it, Microsoft.Data.Sqlite can keep the
    // file open after Dispose, which locks the database file and stops tests from deleting their temporary database.
    public void Dispose()
    {
        _connection.Close();
        SqliteConnection.ClearPool(_connection);
        _connection.Dispose();
    }

    // I create the schema on open, so a first run needs no setup step and no manual database file.
    // value and peak are stored as TEXT. SQLite has no decimal type, and a REAL column would turn 69.01 into a
    // binary double, so I keep the exact decimal text and parse it back with the invariant culture.
    // The alerts key (rule, device, metric, start) is a second line of defence for idempotency, on top of the delete-and-rewrite.
    private void EnsureSchema()
    {
        using var command = _connection.CreateCommand();
        command.CommandText =
            """
            CREATE TABLE IF NOT EXISTS readings (
              device_id TEXT NOT NULL,
              metric TEXT NOT NULL,
              ts TEXT NOT NULL,
              seq INTEGER NOT NULL,
              value TEXT NOT NULL,
              PRIMARY KEY (device_id, metric, ts, seq)
            );

            CREATE TABLE IF NOT EXISTS rule_results (
              device_id TEXT NOT NULL,
              metric TEXT NOT NULL,
              ts TEXT NOT NULL,
              seq INTEGER NOT NULL,
              acceptable INTEGER NOT NULL,
              reasons_json TEXT NOT NULL,
              PRIMARY KEY (device_id, metric, ts, seq)
            );

            CREATE TABLE IF NOT EXISTS alerts (
              rule_id TEXT NOT NULL,
              device_id TEXT NOT NULL,
              metric TEXT NOT NULL,
              start_ts TEXT NOT NULL,
              end_ts TEXT NOT NULL,
              peak TEXT NOT NULL,
              PRIMARY KEY (rule_id, device_id, metric, start_ts)
            );
            """;
        command.ExecuteNonQuery();
    }

    private int Scalar(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static void BindReading(SqliteCommand command, ReadingEntity reading)
    {
        command.Parameters.AddWithValue("$device", reading.DeviceId);
        command.Parameters.AddWithValue("$metric", reading.Metric);
        command.Parameters.AddWithValue("$ts", Format(reading.Timestamp));
        command.Parameters.AddWithValue("$seq", reading.Seq);
        command.Parameters.AddWithValue("$value", reading.Value.ToString(CultureInfo.InvariantCulture));
    }

    // Fixed width, including fractional seconds, so a text comparison orders timestamps
    // the same way event time does and two readings in the same second stay distinct.
    private const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";

    private static string Format(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToString(TimestampFormat, CultureInfo.InvariantCulture);

    private static DateTimeOffset Parse(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
