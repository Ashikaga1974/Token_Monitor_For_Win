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
    public void GetSessionSnapshots_IgnoresSnapshotsWithoutReset()
    {
        var store = new SqliteSnapshotStore(_dbPath);
        var timestamp = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        store.InsertSnapshot(new SnapshotRecord { Timestamp = timestamp, FiveHourUtilization = 0.1 });
        store.InsertSnapshot(new SnapshotRecord
        {
            Timestamp = timestamp.AddMinutes(5),
            FiveHourUtilization = 0.42,
            FiveHourResetsAt = timestamp.AddHours(3),
            SevenDayAllUtilization = 0.17,
            SevenDayAllResetsAt = timestamp.AddDays(5),
        });

        SnapshotRecord record = Assert.Single(store.GetSessionSnapshots());

        Assert.Equal(0.42, record.FiveHourUtilization);
        Assert.Equal(timestamp.AddHours(3), record.FiveHourResetsAt);
        Assert.Equal(0.17, record.SevenDayAllUtilization);
        Assert.Equal(timestamp.AddDays(5), record.SevenDayAllResetsAt);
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

    [Fact]
    public void DeleteSnapshotsBefore_RemovesOnlyOlderSnapshots()
    {
        var store = new SqliteSnapshotStore(_dbPath);
        var now = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset cutoff = now.AddDays(-31);

        store.InsertSnapshot(new SnapshotRecord { Timestamp = cutoff.AddDays(-5), FiveHourUtilization = 0.10, SevenDayAllUtilization = 0.10 });
        store.InsertSnapshot(new SnapshotRecord { Timestamp = cutoff.AddMinutes(-1), FiveHourUtilization = 0.20, SevenDayAllUtilization = 0.20 });
        store.InsertSnapshot(new SnapshotRecord { Timestamp = cutoff, FiveHourUtilization = 0.30, SevenDayAllUtilization = 0.30 });
        store.InsertSnapshot(new SnapshotRecord { Timestamp = now, FiveHourUtilization = 0.40, SevenDayAllUtilization = 0.40 });

        int deleted = store.DeleteSnapshotsBefore(cutoff);

        IReadOnlyList<SnapshotRecord> remaining = store.GetSnapshotsSince(DateTimeOffset.MinValue);
        Assert.Equal(2, deleted);
        Assert.Equal([cutoff, now], remaining.Select(r => r.Timestamp));
    }

    [Fact]
    public void Vacuum_AfterDelete_ShrinksFileAndKeepsRemainingData()
    {
        var store = new SqliteSnapshotStore(_dbPath);
        var baseTime = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        string payload = new('x', 4000);
        for (int i = 0; i < 200; i++)
        {
            store.InsertSnapshot(new SnapshotRecord
            {
                Timestamp = baseTime.AddMinutes(5 * i),
                FiveHourUtilization = (i % 2) * 0.5,
                SevenDayAllUtilization = 0.10 + (i * 0.001),
                RawResponse = payload,
            });
        }

        DateTimeOffset cutoff = baseTime.AddMinutes(5 * 190);
        store.DeleteSnapshotsBefore(cutoff);
        long sizeBefore = new FileInfo(_dbPath).Length;

        store.Vacuum();

        Assert.True(new FileInfo(_dbPath).Length < sizeBefore);
        Assert.Equal(10, store.GetSnapshotsSince(DateTimeOffset.MinValue).Count);
    }

    [Fact]
    public void DeleteSnapshotsBefore_EmptyDatabase_ReturnsZero()
    {
        var store = new SqliteSnapshotStore(_dbPath);

        Assert.Equal(0, store.DeleteSnapshotsBefore(DateTimeOffset.UtcNow));
    }
}
