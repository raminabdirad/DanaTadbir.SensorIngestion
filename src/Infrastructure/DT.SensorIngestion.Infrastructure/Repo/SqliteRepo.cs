using System.Globalization;
using System.Text.Json;
using DT.SensorIngestion.Application.Repo;
using DT.SensorIngestion.Domain.Evaluation;
using DT.SensorIngestion.Domain.Readings;
using DT.SensorIngestion.Domain.Rules;
using Microsoft.Data.Sqlite;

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

    public void Dispose()
    {
        _connection.Close();
        SqliteConnection.ClearPool(_connection);
        _connection.Dispose();
    }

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
