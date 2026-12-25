namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// The part of a session that falls on one calendar day. A session across midnight has one segment per day.
/// </summary>
/// <param name="Session">The session this segment belongs to.</param>
/// <param name="Offset">Start of the segment as a share of the day (0.0 to 1.0).</param>
/// <param name="Extent">Length of the segment as a share of the day.</param>
/// <param name="Fill">Share of this segment covered by the usage bar that runs across the whole session.</param>
/// <param name="IsMain">Whether this is the longer part, which carries the label.</param>
public sealed record HistorySegment(
    SessionHistoryEntry Session, double Offset, double Extent, double Fill, bool IsMain);
