using System.Globalization;
using Microsoft.Data.Sqlite;
using TokenMonitorForCcInWin.Core.Configuration;
using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Core.Storage;

/// <summary>
/// SQLite persistence for usage snapshots. Port of backend/storage.py.
/// </summary>
public sealed class SqliteSnapshotStore : ISnapshotStore
{
    private const string Schema = """
        CREATE TABLE IF NOT EXISTS usage_snapshots (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            timestamp TEXT NOT NULL,
            five_hour_utilization REAL,
            five_hour_resets_at TEXT,
            seven_day_all_utilization REAL,
            seven_day_all_resets_at TEXT,
            seven_day_sonnet_utilization REAL,
            seven_day_sonnet_resets_at TEXT,
            raw_response TEXT
        );
        CREATE INDEX IF NOT EXISTS idx_snapshots_timestamp ON usage_snapshots(timestamp);
        """;

    private readonly string _connectionString;

    /// <summary>
    /// Creates the store. Without a path, the default database under %LOCALAPPDATA% is used.
    /// </summary>
    public SqliteSnapshotStore(string? dbPath = null)
    {
        string path = dbPath ?? ClaudePaths.HistoryDbPath;
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        using SqliteConnection connection = OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = Schema;
        command.ExecuteNonQuery();
    }

    /// <inheritdoc />
    public void InsertSnapshot(SnapshotRecord snapshot)
    {
        DateTimeOffset timestamp = snapshot.Timestamp;
        double? fiveHourUtil = snapshot.FiveHourUtilization;
        double? sevenDayUtil = snapshot.SevenDayAllUtilization;

        using SqliteConnection connection = OpenConnection();

        (double? lastFh, double? lastSd, DateTimeOffset? lastDt) = ReadLatestForDedup(connection);
        if (lastDt is not null)
        {
            // If the 5h value is missing in the statusline input, carry the last valid 5h value forward
            if (fiveHourUtil is null && lastFh is not null)
            {
                fiveHourUtil = lastFh;
            }

            // Ignore a corrupted drop to 0 % if there was established usage recently
            if (lastSd is > 0.05 && sevenDayUtil == 0.0
                && (timestamp - lastDt.Value).TotalSeconds < 3600)
            {
                return;
            }

            // Deduplicate: skip if within 60s and the change is negligible (< 1.5 %)
            if ((timestamp - lastDt.Value).TotalSeconds < 60)
            {
                double sdDiff = Math.Abs((lastSd ?? 0.0) - (sevenDayUtil ?? 0.0));
                double fhDiff = Math.Abs((lastFh ?? 0.0) - (fiveHourUtil ?? 0.0));
                if (sdDiff < 0.015 && fhDiff < 0.015)
                {
                    return;
                }
            }
        }

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO usage_snapshots (
                timestamp,
                five_hour_utilization, five_hour_resets_at,
                seven_day_all_utilization, seven_day_all_resets_at,
                seven_day_sonnet_utilization, seven_day_sonnet_resets_at,
                raw_response
            ) VALUES (
                $timestamp,
                $fhUtil, $fhResets,
                $sdUtil, $sdResets,
                $sonnetUtil, $sonnetResets,
                $raw
            )
            """;
        command.Parameters.AddWithValue("$timestamp", FormatTime(timestamp));
        command.Parameters.AddWithValue("$fhUtil", (object?)fiveHourUtil ?? DBNull.Value);
        command.Parameters.AddWithValue("$fhResets", (object?)FormatNullableTime(snapshot.FiveHourResetsAt) ?? DBNull.Value);
        command.Parameters.AddWithValue("$sdUtil", (object?)sevenDayUtil ?? DBNull.Value);
        command.Parameters.AddWithValue("$sdResets", (object?)FormatNullableTime(snapshot.SevenDayAllResetsAt) ?? DBNull.Value);
        command.Parameters.AddWithValue("$sonnetUtil", (object?)snapshot.SevenDaySonnetUtilization ?? DBNull.Value);
        command.Parameters.AddWithValue("$sonnetResets", (object?)FormatNullableTime(snapshot.SevenDaySonnetResetsAt) ?? DBNull.Value);
        command.Parameters.AddWithValue("$raw", (object?)snapshot.RawResponse ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    /// <inheritdoc />
    public IReadOnlyList<SnapshotRecord> GetSnapshotsSince(DateTimeOffset since)
    {
        using SqliteConnection connection = OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM usage_snapshots WHERE timestamp >= $since ORDER BY timestamp ASC";
        command.Parameters.AddWithValue("$since", FormatTime(since));

        var results = new List<SnapshotRecord>();
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            SnapshotRecord? record = ReadRecord(reader);
            if (record is not null)
            {
                results.Add(record);
            }
        }

        return results;
    }

    /// <inheritdoc />
    public IReadOnlyList<SnapshotRecord> GetSessionSnapshots()
    {
        using SqliteConnection connection = OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        // raw_response is left out on purpose: that column makes up most of the database size
        command.CommandText = """
            SELECT timestamp, five_hour_utilization, five_hour_resets_at,
                   seven_day_all_utilization, seven_day_all_resets_at
            FROM usage_snapshots
            WHERE five_hour_utilization IS NOT NULL AND five_hour_resets_at IS NOT NULL
            ORDER BY timestamp ASC
            """;

        var results = new List<SnapshotRecord>();
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            SnapshotRecord? record = ReadSessionRecord(reader);
            if (record is not null)
            {
                results.Add(record);
            }
        }

        return results;
    }

    /// <inheritdoc />
    public SnapshotRecord? GetLatestSnapshot()
    {
        using SqliteConnection connection = OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM usage_snapshots ORDER BY timestamp DESC LIMIT 1";

        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read() ? ReadRecord(reader) : null;
    }

    /// <inheritdoc />
    public int DeleteSnapshotsBefore(DateTimeOffset cutoff)
    {
        using SqliteConnection connection = OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM usage_snapshots WHERE timestamp < $cutoff";
        command.Parameters.AddWithValue("$cutoff", FormatTime(cutoff));
        return command.ExecuteNonQuery();
    }

    /// <inheritdoc />
    public void Vacuum()
    {
        using SqliteConnection connection = OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "VACUUM";
        command.ExecuteNonQuery();
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    /// <summary>
    /// Reads the values of the newest record that the dedup check needs.
    /// </summary>
    private static (double? FiveHour, double? SevenDay, DateTimeOffset? Timestamp) ReadLatestForDedup(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            "SELECT five_hour_utilization, seven_day_all_utilization, timestamp " +
            "FROM usage_snapshots ORDER BY timestamp DESC LIMIT 1";

        using SqliteDataReader reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return (null, null, null);
        }

        double? fiveHour = reader.IsDBNull(0) ? null : reader.GetDouble(0);
        double? sevenDay = reader.IsDBNull(1) ? null : reader.GetDouble(1);
        DateTimeOffset? timestamp = reader.IsDBNull(2) ? null : ParseTime(reader.GetString(2));
        return (fiveHour, sevenDay, timestamp);
    }

    /// <summary>
    /// Builds a snapshot from the current reader row. Returns null on parse errors.
    /// </summary>
    private static SnapshotRecord? ReadRecord(SqliteDataReader reader)
    {
        try
        {
            return new SnapshotRecord
            {
                Timestamp = ParseTime(reader.GetString(reader.GetOrdinal("timestamp"))),
                FiveHourUtilization = GetNullableDouble(reader, "five_hour_utilization"),
                FiveHourResetsAt = GetNullableTime(reader, "five_hour_resets_at"),
                SevenDayAllUtilization = GetNullableDouble(reader, "seven_day_all_utilization"),
                SevenDayAllResetsAt = GetNullableTime(reader, "seven_day_all_resets_at"),
                SevenDaySonnetUtilization = GetNullableDouble(reader, "seven_day_sonnet_utilization"),
                SevenDaySonnetResetsAt = GetNullableTime(reader, "seven_day_sonnet_resets_at"),
                RawResponse = GetNullableString(reader, "raw_response"),
            };
        }
        catch (FormatException)
        {
            // Damaged timestamp -> skip the record
            return null;
        }
    }

    /// <summary>
    /// Builds a snapshot from a row of the session query. Returns null on parse errors.
    /// </summary>
    private static SnapshotRecord? ReadSessionRecord(SqliteDataReader reader)
    {
        try
        {
            return new SnapshotRecord
            {
                Timestamp = ParseTime(reader.GetString(reader.GetOrdinal("timestamp"))),
                FiveHourUtilization = GetNullableDouble(reader, "five_hour_utilization"),
                FiveHourResetsAt = GetNullableTime(reader, "five_hour_resets_at"),
                SevenDayAllUtilization = GetNullableDouble(reader, "seven_day_all_utilization"),
                SevenDayAllResetsAt = GetNullableTime(reader, "seven_day_all_resets_at"),
            };
        }
        catch (FormatException)
        {
            // Damaged timestamp -> skip the record
            return null;
        }
    }

    private static double? GetNullableDouble(SqliteDataReader reader, string column)
    {
        int ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetDouble(ordinal);
    }

    private static string? GetNullableString(SqliteDataReader reader, string column)
    {
        int ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    private static DateTimeOffset? GetNullableTime(SqliteDataReader reader, string column)
    {
        int ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : ParseTime(reader.GetString(ordinal));
    }

    /// <summary>
    /// Formats a point in time as a UTC ISO 8601 string for storage.
    /// </summary>
    private static string FormatTime(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static string? FormatNullableTime(DateTimeOffset? value) =>
        value is null ? null : FormatTime(value.Value);

    private static DateTimeOffset ParseTime(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
