using System.Management;
using System.Runtime.Versioning;

namespace TokenMonitorForCcInWin.Core.Process;

/// <summary>
/// Windows implementation of process detection via WMI (Win32_Process.CommandLine).
/// Replaces the /proc based detection of the Linux original (backend/process.py).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WmiClaudeProcessDetector : IClaudeProcessDetector
{
    // Exclude monitoring tools and the Chrome native messaging host
    private static readonly string[] ExcludedKeywords = ["token-monitor", "tokenmonitor", "ccburn", "--chrome-native-host"];

    /// <inheritdoc />
    public bool IsClaudeProcessRunning() => QueryCommandLines().Any(IsClaudeCommandLine);

    /// <inheritdoc />
    public int CountActiveSessions() => CountClaudeSessions(QueryCommandLines());

    /// <summary>
    /// Reads the command lines of all potentially relevant processes via WMI.
    /// </summary>
    private static List<string?> QueryCommandLines()
    {
        // Pre-select relevant processes by name to keep the WMI query small
        const string query =
            "SELECT CommandLine FROM Win32_Process WHERE " +
            "Name = 'claude.exe' OR Name = 'node.exe' OR Name = 'bun.exe' OR " +
            "Name = 'deno.exe' OR Name = 'Code.exe' OR Name = 'Code - Insiders.exe'";

        using var searcher = new ManagementObjectSearcher(query);
        using ManagementObjectCollection results = searcher.Get();

        var commandLines = new List<string?>();
        foreach (ManagementBaseObject process in results)
        {
            using (process)
            {
                commandLines.Add(process["CommandLine"] as string);
            }
        }

        return commandLines;
    }

    /// <summary>
    /// Counts standalone Claude sessions based on their command lines.
    /// </summary>
    internal static int CountClaudeSessions(IEnumerable<string?> commandLines) =>
        commandLines.Count(IsClaudeSessionProcess);

    /// <summary>
    /// Decides whether a command line is a standalone Claude instance. Unlike
    /// IsClaudeCommandLine, VS Code subprocesses (--type=) are not counted, because every active
    /// session (including the one of the VS Code extension) runs as its own claude process.
    /// </summary>
    internal static bool IsClaudeSessionProcess(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return false;
        }

        string line = commandLine.ToLowerInvariant();

        foreach (string excluded in ExcludedKeywords)
        {
            if (line.Contains(excluded))
            {
                return false;
            }
        }

        // VS Code helper processes (renderer, extensionHost, gpu, ...) are not standalone sessions
        if (line.Contains("--type="))
        {
            return false;
        }

        // Native claude CLI binary or versioned install directory
        if (line.Contains("claude.exe") || line.Contains("\\claude\\versions\\"))
        {
            return true;
        }

        // Node/Bun/Deno wrapper that starts a Claude script
        if ((line.Contains("node.exe") || line.Contains("bun.exe") || line.Contains("deno.exe"))
            && line.Contains("claude"))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Decides whether a command line belongs to an active Claude session.
    /// </summary>
    internal static bool IsClaudeCommandLine(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return false;
        }

        string line = commandLine.ToLowerInvariant();

        // Ignore monitoring tools and the Chrome native messaging host
        foreach (string excluded in ExcludedKeywords)
        {
            if (line.Contains(excluded))
            {
                return false;
            }
        }

        // Native claude CLI binary
        if (line.Contains("claude.exe") || line.Contains("\\claude\\versions\\"))
        {
            return true;
        }

        // Direct reference to the Claude Code extension or the npm package
        if (line.Contains("anthropic.claude-code") || line.Contains("claude-code"))
        {
            return true;
        }

        // Node/Bun/Deno/Electron wrapper that starts a Claude script
        if ((line.Contains("node.exe") || line.Contains("bun.exe") || line.Contains("deno.exe"))
            && line.Contains("claude"))
        {
            return true;
        }

        // VS Code with the Claude Code extension installed
        if ((line.Contains("code.exe") || line.Contains("--type=extensionhost"))
            && HasClaudeVsCodeExtension())
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Checks whether the official Claude Code extension is installed in a VS Code profile.
    /// </summary>
    private static bool HasClaudeVsCodeExtension()
    {
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] candidateDirs =
        [
            Path.Combine(userProfile, ".vscode", "extensions"),
            Path.Combine(userProfile, ".vscode-insiders", "extensions"),
            Path.Combine(userProfile, ".vscode-oss", "extensions"),
        ];

        foreach (string extensionsDir in candidateDirs)
        {
            if (!Directory.Exists(extensionsDir))
            {
                continue;
            }

            try
            {
                foreach (string child in Directory.EnumerateDirectories(extensionsDir))
                {
                    string name = Path.GetFileName(child).ToLowerInvariant();
                    if (name.StartsWith("anthropic.claude-code", StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                // Directory not readable -> check the next profile
            }
            catch (DirectoryNotFoundException)
            {
                // Directory was removed in the meantime -> check the next profile
            }
        }

        return false;
    }
}
