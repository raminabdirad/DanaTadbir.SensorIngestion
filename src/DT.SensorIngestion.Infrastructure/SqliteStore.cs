using System.Globalization;
using System.Text.Json;
using DT.SensorIngestion.Application;
using DT.SensorIngestion.Domain;
using Microsoft.Data.Sqlite;

namespace DT.SensorIngestion.Infrastructure;

public sealed class SqliteStore : ISensorStore, IDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteStore(string databasePath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(databasePath));
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        _connection = new SqliteConnection($"Data Source={databasePath}");
        _connection.Open();
        EnsureSchema();
    }

    public bool TryInsertReading(Reading reading)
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

    public void ReplaceRuleResults(IReadOnlyList<ReadingEvaluation> evaluations)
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

    public void ReplaceAlerts(IReadOnlyList<Alert> alerts)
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

    public IReadOnlyList<Reading> GetAcceptableReadings(string deviceId, string metric, DateTimeOffset from, DateTimeOffset to)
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

        var readings = new List<Reading>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            readings.Add(new Reading(
                reader.GetString(0),
                reader.GetString(1),
                Parse(reader.GetString(2)),
                decimal.Parse(reader.GetString(4), CultureInfo.InvariantCulture),
                reader.GetInt32(3)));
        }

        return readings;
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

    private static void BindReading(SqliteCommand command, Reading reading)
    {
        command.Parameters.AddWithValue("$device", reading.DeviceId);
        command.Parameters.AddWithValue("$metric", reading.Metric);
        command.Parameters.AddWithValue("$ts", Format(reading.Timestamp));
        command.Parameters.AddWithValue("$seq", reading.Seq);
        command.Parameters.AddWithValue("$value", reading.Value.ToString(CultureInfo.InvariantCulture));
    }

    private static string Format(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static DateTimeOffset Parse(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
