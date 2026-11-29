namespace TokenMonitorForCcInWin.Core.Process;

/// <summary>
/// Detects whether an active Claude Code session (CLI or VS Code extension) is running.
/// </summary>
public interface IClaudeProcessDetector
{
    /// <summary>
    /// Checks whether an active Claude Code session or a related VS Code session is running.
    /// </summary>
    bool IsClaudeProcessRunning();

    /// <summary>
    /// Counts the Claude Code instances currently running. Defaults to 1 if at least
    /// one session is running, otherwise 0. Implementations with process access count exactly.
    /// </summary>
    int CountActiveSessions() => IsClaudeProcessRunning() ? 1 : 0;
}
