using TokenMonitorForCcInWin.Core.Models;
using TokenMonitorForCcInWin.Core.Storage;
using Xunit;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for the SQLite persistence, including dedup behavior.
/// </summary>
public class SqliteSnapshotStoreTests : IDisposable
{
    private readonly string _dbPath;

    public SqliteSnapshotStoreTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"tokenmonitor_test_{Guid.NewGuid():N}.db");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }

    [Fact]
    public void InsertAndRetrieve_RoundTripsValues()
    {
        var store = new SqliteSnapshotStore(_dbPath);
        var timestamp = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        var snapshot = new SnapshotRecord
        {
            Timestamp = timestamp,
            FiveHourUtilization = 0.42,
            FiveHourResetsAt = timestamp.AddHours(3),
            SevenDayAllUtilization = 0.17,
            SevenDayAllResetsAt = timestamp.AddDays(5),
        };

        store.InsertSnapshot(snapshot);
        SnapshotRecord? latest = store.GetLatestSnapshot();

        Assert.NotNull(latest);
        Assert.Equal(0.42, latest!.FiveHourUtilization);
        Assert.Equal(0.17, latest.SevenDayAllUtilization);
        Assert.Equal(timestamp, latest.Timestamp);
        Assert.Equal(timestamp.AddHours(3), latest.FiveHourResetsAt);
    }

    [Fact]
    public void InsertSnapshot_SkipsNegligibleChangeWithin60Seconds()
    {
        var store = new SqliteSnapshotStore(_dbPath);
        var baseTime = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);

        store.InsertSnapshot(new SnapshotRecord { Timestamp = baseTime, FiveHourUtilization = 0.20, SevenDayAllUtilization = 0.10 });
        // 30s later, values practically unchanged -> dedup kicks in
        store.InsertSnapshot(new SnapshotRecord { Timestamp = baseTime.AddSeconds(30), FiveHourUtilization = 0.205, SevenDayAllUtilization = 0.10 });

        IReadOnlyList<SnapshotRecord> all = store.GetSnapshotsSince(baseTime.AddMinutes(-1));
        Assert.Single(all);
    }

    [Fact]
    public void InsertSnapshot_KeepsDistinctChanges()
    {
        var store = new SqliteSnapshotStore(_dbPath);
        var baseTime = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);

        store.InsertSnapshot(new SnapshotRecord { Timestamp = baseTime, FiveHourUtilization = 0.20, SevenDayAllUtilization = 0.10 });
        // 5 minutes later, clear change -> gets stored
        store.InsertSnapshot(new SnapshotRecord { Timestamp = baseTime.AddMinutes(5), FiveHourUtilization = 0.40, SevenDayAllUtilization = 0.12 });

        IReadOnlyList<SnapshotRecord> all = store.GetSnapshotsSince(baseTime.AddMinutes(-1));
        Assert.Equal(2, all.Count);
    }
}
