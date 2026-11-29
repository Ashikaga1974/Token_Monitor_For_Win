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
    /// Returns the newest stored snapshot, or null if none exists.
    /// </summary>
    SnapshotRecord? GetLatestSnapshot();
}
