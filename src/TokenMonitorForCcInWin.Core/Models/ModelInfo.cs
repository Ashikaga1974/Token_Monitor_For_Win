namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// The Claude model currently in use, with technical ID and display name.
/// </summary>
public sealed record ModelInfo(string Id, string DisplayName);
