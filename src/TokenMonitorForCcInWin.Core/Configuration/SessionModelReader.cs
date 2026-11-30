using System.ComponentModel;
using System.Text.Json;
using DiagnosticsProcess = System.Diagnostics.Process;

namespace TokenMonitorForCcInWin.Core.Configuration;

/// <summary>
/// Determines the model of every running Claude Code instance. Each instance writes
/// sessions\&lt;pid&gt;.json into the config directory with its PID, process start time and session ID.
/// The session ID names the main transcript, whose last assistant reply holds the model in use.
/// </summary>
public static class SessionModelReader
{
    /// <summary>
    /// Returns one model ID per running instance whose transcript contains an assistant reply.
    /// Instances without a reply yet (fresh session) are skipped.
    /// </summary>
    /// <param name="configDir">Claude Code config directory (contains sessions and projects).</param>
    /// <param name="isSessionAlive">
    /// Checks whether the PID is running and, if a start time is known, belongs to the same process.
    /// Defaults to a check against the live process list.
    /// </param>
    public static IReadOnlyList<string> ReadActiveModelIds(string configDir, Func<int, long?, bool>? isSessionAlive = null)
    {
        Func<int, long?, bool> aliveCheck = isSessionAlive ?? IsProcessAlive;
        string projectsDir = Path.Combine(configDir, "projects");
        List<string> modelIds = [];

        foreach (SessionEntry session in ReadSessionEntries(Path.Combine(configDir, "sessions")))
        {
            if (!aliveCheck(session.Pid, session.ProcStart))
            {
                continue;
            }

            string? modelId = TryReadSessionModel(projectsDir, session.SessionId);
            if (modelId is not null)
            {
                modelIds.Add(modelId);
            }
        }

        return modelIds;
    }

    /// <summary>
    /// Parses all session files. Broken or locked files are skipped.
    /// </summary>
    internal static List<SessionEntry> ReadSessionEntries(string sessionsDir)
    {
        List<SessionEntry> entries = [];
        if (!Directory.Exists(sessionsDir))
        {
            return entries;
        }

        try
        {
            foreach (string path in Directory.EnumerateFiles(sessionsDir, "*.json", SearchOption.TopDirectoryOnly))
            {
                SessionEntry? entry = TryReadSessionEntry(path);
                if (entry is not null)
                {
                    entries.Add(entry);
                }
            }
        }
        catch (IOException)
        {
            // Directory changed while enumerating -> use what was read so far
        }
        catch (UnauthorizedAccessException)
        {
            // Directory not readable -> no sessions
        }

        return entries;
    }

    private static SessionEntry? TryReadSessionEntry(string path)
    {
        try
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using JsonDocument document = JsonDocument.Parse(stream);
            JsonElement root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("pid", out JsonElement pidElement)
                || !pidElement.TryGetInt32(out int pid)
                || !root.TryGetProperty("sessionId", out JsonElement sessionElement)
                || sessionElement.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            string sessionId = sessionElement.GetString() ?? string.Empty;
            if (!IsSafeFileName(sessionId))
            {
                return null;
            }

            return new SessionEntry(pid, sessionId, ReadProcStart(root));
        }
        catch (JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// procStart is the process creation time as a Windows FILETIME, stored as a string.
    /// </summary>
    private static long? ReadProcStart(JsonElement root)
    {
        if (!root.TryGetProperty("procStart", out JsonElement element))
        {
            return null;
        }

        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out long number))
        {
            return number;
        }

        if (element.ValueKind == JsonValueKind.String && long.TryParse(element.GetString(), out long parsed))
        {
            return parsed;
        }

        return null;
    }

    // The session ID becomes part of a file name, so it must not be able to leave the projects folder
    private static bool IsSafeFileName(string value) =>
        value.Length > 0 && value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && value != "." && value != "..";

    /// <summary>
    /// Finds the main transcript of a session (top level of a project folder, never a subagent
    /// transcript) and reads its last model ID.
    /// </summary>
    internal static string? TryReadSessionModel(string projectsDir, string sessionId)
    {
        if (!Directory.Exists(projectsDir))
        {
            return null;
        }

        try
        {
            string fileName = $"{sessionId}.jsonl";
            string? transcript = Directory.EnumerateDirectories(projectsDir)
                .Select(dir => Path.Combine(dir, fileName))
                .FirstOrDefault(File.Exists);

            return transcript is null ? null : TranscriptModelReader.FindLastModelIdGrowing(transcript);
        }
        catch (IOException)
        {
            // Transcript locked/deleted -> try again on the next refresh
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Checks whether the PID runs and matches the recorded start time. Without the start time check a
    /// stale session file whose PID was reused by another process would count as a live instance.
    /// </summary>
    private static bool IsProcessAlive(int pid, long? procStart)
    {
        try
        {
            using DiagnosticsProcess process = DiagnosticsProcess.GetProcessById(pid);
            if (procStart is null)
            {
                return true;
            }

            return process.StartTime.ToFileTimeUtc() == procStart.Value;
        }
        catch (ArgumentException)
        {
            // PID no longer running
            return false;
        }
        catch (InvalidOperationException)
        {
            // Process exited between the lookup and the start time query
            return false;
        }
        catch (Win32Exception)
        {
            // Start time not readable (access denied) -> the process exists, so count it
            return true;
        }
    }

    /// <summary>
    /// The relevant content of a sessions\&lt;pid&gt;.json file.
    /// </summary>
    internal sealed record SessionEntry(int Pid, string SessionId, long? ProcStart);
}
