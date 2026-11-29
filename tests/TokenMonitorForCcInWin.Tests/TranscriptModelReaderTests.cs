using TokenMonitorForCcInWin.Core.Configuration;
using Xunit;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for reading the most recently used model from Claude Code transcripts.
/// </summary>
public sealed class TranscriptModelReaderTests : IDisposable
{
    private readonly string _projectsDir =
        Path.Combine(Path.GetTempPath(), "TranscriptModelReaderTests_" + Guid.NewGuid().ToString("N"));

    public TranscriptModelReaderTests() => Directory.CreateDirectory(_projectsDir);

    public void Dispose() => Directory.Delete(_projectsDir, recursive: true);

    private static string AssistantLine(string model) =>
        $$$"""{"type":"assistant","message":{"model":"{{{model}}}","role":"assistant"}}""";

    private const string UserLine = """{"type":"user","message":{"role":"user","content":"hi"}}""";

    private string WriteTranscript(string project, string name, DateTime lastWriteUtc, params string[] lines)
    {
        string dir = Path.Combine(_projectsDir, project);
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, name);
        File.WriteAllLines(path, lines);
        File.SetLastWriteTimeUtc(path, lastWriteUtc);
        return path;
    }

    [Fact]
    public void FindLastModelId_TakesLastAssistantMessage()
    {
        string jsonl = string.Join('\n', AssistantLine("claude-sonnet-5-5"), UserLine, AssistantLine("claude-opus-5-5"), UserLine);

        Assert.Equal("claude-opus-5-5", TranscriptModelReader.FindLastModelId(jsonl));
    }

    [Fact]
    public void FindLastModelId_SkipsSyntheticAndBrokenLines()
    {
        string jsonl = string.Join('\n', AssistantLine("claude-opus-4-8"), AssistantLine("<synthetic>"), "{\"type\":\"assistant\",\"model\"");

        Assert.Equal("claude-opus-4-8", TranscriptModelReader.FindLastModelId(jsonl));
    }

    [Fact]
    public void FindLastModelId_NoAssistant_ReturnsNull()
    {
        Assert.Null(TranscriptModelReader.FindLastModelId(UserLine));
    }

    [Fact]
    public void TryReadLatestModelId_UsesNewestTranscriptAcrossProjects()
    {
        DateTime now = DateTime.UtcNow;
        WriteTranscript("project-a", "old.jsonl", now.AddHours(-2), AssistantLine("claude-sonnet-5-5"));
        WriteTranscript("project-b", "new.jsonl", now, AssistantLine("claude-opus-5-5"));

        Assert.Equal("claude-opus-5-5", TranscriptModelReader.TryReadLatestModelId(_projectsDir));
    }

    [Fact]
    public void TryReadLatestModelId_IgnoresSubagentTranscripts()
    {
        DateTime now = DateTime.UtcNow;
        WriteTranscript("project-a", "main.jsonl", now.AddMinutes(-5), AssistantLine("claude-opus-5-5"));
        WriteTranscript(Path.Combine("project-a", "session", "subagents"), "agent.jsonl", now, AssistantLine("claude-haiku-5-5"));

        Assert.Equal("claude-opus-5-5", TranscriptModelReader.TryReadLatestModelId(_projectsDir));
    }

    [Fact]
    public void TryReadLatestModelId_MissingDirectory_ReturnsNull()
    {
        Assert.Null(TranscriptModelReader.TryReadLatestModelId(Path.Combine(_projectsDir, "does-not-exist")));
    }

    [Fact]
    public void FindLastModelIdGrowing_AssistantBeforeLargeToolResult_GrowsWindowUntilFound()
    {
        // Large tool result (e.g. an image as base64) after the last answer
        string bigToolResult = $$$"""{"type":"user","message":{"content":"{{{new string('A', 5000)}}}"}}""";
        string path = WriteTranscript("project-a", "big.jsonl", DateTime.UtcNow,
            AssistantLine("claude-opus-5-5"), bigToolResult);

        Assert.Equal("claude-opus-5-5", TranscriptModelReader.FindLastModelIdGrowing(path, initialBytes: 100, maxBytes: 100_000));
    }

    [Fact]
    public void FindLastModelIdGrowing_RespectsMaxWindow()
    {
        string bigToolResult = $$$"""{"type":"user","message":{"content":"{{{new string('A', 5000)}}}"}}""";
        string path = WriteTranscript("project-a", "big.jsonl", DateTime.UtcNow,
            AssistantLine("claude-opus-5-5"), bigToolResult);

        Assert.Null(TranscriptModelReader.FindLastModelIdGrowing(path, initialBytes: 100, maxBytes: 1000));
    }

    [Fact]
    public void ReadTail_LargeFile_DropsCutFirstLine()
    {
        string path = WriteTranscript("project-a", "big.jsonl", DateTime.UtcNow,
            new string('x', 100), AssistantLine("claude-opus-5-5"));

        // The tail starts in the middle of the first line -> only the complete second line is kept
        string tail = TranscriptModelReader.ReadTail(path, maxBytes: 80);

        Assert.DoesNotContain("x", tail);
        Assert.Equal("claude-opus-5-5", TranscriptModelReader.FindLastModelId(tail));
    }
}
