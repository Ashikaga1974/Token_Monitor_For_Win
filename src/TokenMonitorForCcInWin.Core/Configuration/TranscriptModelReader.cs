using System.Text;
using System.Text.Json;

namespace TokenMonitorForCcInWin.Core.Configuration;

/// <summary>
/// Finds the model that was actually used last, based on the Claude Code session transcripts.
/// On Windows there is no statusline data like in the KDE original, and the usage API returns no
/// model. So the transcripts are the only reliable source for the active model.
/// </summary>
public static class TranscriptModelReader
{
    /// <summary>
    /// How many bytes are read from the end of the file at first. Transcripts can grow to many MB,
    /// and the last assistant reply is usually near the end.
    /// </summary>
    internal const int TailBytes = 256 * 1024;

    /// <summary>
    /// Upper limit for the read window, which grows step by step. Large tool results (e.g. images as
    /// base64) can push the last reply far toward the start. Without any limit, though, each
    /// refresh could in the worst case read a huge file in full.
    /// </summary>
    internal const int MaxTailBytes = 16 * 1024 * 1024;

    // Claude Code writes this pseudo model for internally generated messages (e.g. cancellations).
    private const string SyntheticModel = "<synthetic>";

    /// <summary>
    /// Returns the model ID of the last assistant message in the most recently modified transcript, or null.
    /// </summary>
    public static string? TryReadLatestModelId(string projectsDir)
    {
        FileInfo? newest = FindNewestTranscript(projectsDir);
        if (newest is null)
        {
            return null;
        }

        try
        {
            return FindLastModelIdGrowing(newest.FullName);
        }
        catch (IOException)
        {
            // File is currently locked/deleted -> try again on the next refresh
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Searches the end of the file for the last model ID and doubles the read window while nothing
    /// is found, until the whole file or <see cref="MaxTailBytes"/> is reached.
    /// </summary>
    internal static string? FindLastModelIdGrowing(string path, int initialBytes = TailBytes, int maxBytes = MaxTailBytes)
    {
        long length = new FileInfo(path).Length;
        int window = initialBytes;

        while (true)
        {
            string? modelId = FindLastModelId(ReadTail(path, window));
            if (modelId is not null || window >= length || window >= maxBytes)
            {
                return modelId;
            }

            window = (int)Math.Min((long)window * 2, maxBytes);
        }
    }

    /// <summary>
    /// Finds the most recently modified transcript. Only the top level of each project folder, because
    /// deeper folders hold subagent transcripts, which often use a different (smaller) model.
    /// </summary>
    internal static FileInfo? FindNewestTranscript(string projectsDir)
    {
        if (!Directory.Exists(projectsDir))
        {
            return null;
        }

        try
        {
            return new DirectoryInfo(projectsDir)
                .EnumerateDirectories()
                .SelectMany(dir => dir.EnumerateFiles("*.jsonl", SearchOption.TopDirectoryOnly))
                .MaxBy(file => file.LastWriteTimeUtc);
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
    /// Reads the last <paramref name="maxBytes"/> bytes as UTF-8. If the excerpt starts in the middle of
    /// the file, the cut-off first line is discarded.
    /// </summary>
    internal static string ReadTail(string path, int maxBytes)
    {
        // ReadWrite sharing, because Claude Code keeps writing to the file while we read it
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        long start = Math.Max(0, stream.Length - maxBytes);
        stream.Seek(start, SeekOrigin.Begin);

        var buffer = new byte[stream.Length - start];
        stream.ReadExactly(buffer);
        string text = Encoding.UTF8.GetString(buffer);

        if (start > 0)
        {
            int firstBreak = text.IndexOf('\n');
            text = firstBreak < 0 ? string.Empty : text[(firstBreak + 1)..];
        }

        return text;
    }

    /// <summary>
    /// Searches JSONL text from the end for the last assistant message with a real model ID.
    /// </summary>
    internal static string? FindLastModelId(string jsonl)
    {
        string[] lines = jsonl.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (int i = lines.Length - 1; i >= 0; i--)
        {
            // Cheap pre-filter so not every line gets parsed
            if (!lines[i].Contains("\"model\"", StringComparison.Ordinal))
            {
                continue;
            }

            string? modelId = TryParseAssistantModel(lines[i]);
            if (modelId is not null)
            {
                return modelId;
            }
        }

        return null;
    }

    private static string? TryParseAssistantModel(string line)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(line);
            JsonElement root = document.RootElement;

            bool isAssistant = root.TryGetProperty("type", out JsonElement type)
                && type.ValueKind == JsonValueKind.String
                && type.GetString() == "assistant";

            if (!isAssistant
                || !root.TryGetProperty("message", out JsonElement message)
                || message.ValueKind != JsonValueKind.Object
                || !message.TryGetProperty("model", out JsonElement model)
                || model.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            string id = model.GetString()?.Trim() ?? string.Empty;
            return id.Length == 0 || id == SyntheticModel ? null : id;
        }
        catch (JsonException)
        {
            // Truncated or unrelated line -> skip
            return null;
        }
    }
}
