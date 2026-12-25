using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Core.Storage;

/// <summary>
/// Persistence for usage snapshots.
/// </summary>
public interface ISnapshotStore
{
    /// <summary>
    /// Stores a new snapshot. Includes dedup and dropout filters, like the Python backend.
    /// </summary>
    void InsertSnapshot(SnapshotRecord snapshot);

    /// <summary>
    /// Returns all snapshots from the given point in time on, sorted ascending.
    /// </summary>
    IReadOnlyList<SnapshotRecord> GetSnapshotsSince(DateTimeOffset since);

    /// <summary>
    /// Returns the limit values of all snapshots that belong to a 5-hour window, sorted ascending.
    /// Sonnet values and <see cref="SnapshotRecord.RawResponse"/> are not loaded.
    /// </summary>
    IReadOnlyList<SnapshotRecord> GetSessionSnapshots();

    /// <summary>
    /// Returns the newest stored snapshot, or null if none exists.
    /// </summary>
    SnapshotRecord? GetLatestSnapshot();

    /// <summary>
    /// Deletes all snapshots older than the given point in time and returns the number of deleted rows.
    /// </summary>
    int DeleteSnapshotsBefore(DateTimeOffset cutoff);

    /// <summary>
    /// Rebuilds the database file so that space freed by deleted snapshots is returned to the file system.
    /// </summary>
    void Vacuum();
}
