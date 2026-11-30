using TokenMonitorForCcInWin.Core.Configuration;
using Xunit;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for mapping running Claude Code instances to their transcript model.
/// </summary>
public sealed class SessionModelReaderTests : IDisposable
{
    private readonly string _configDir =
        Path.Combine(Path.GetTempPath(), "SessionModelReaderTests_" + Guid.NewGuid().ToString("N"));

    public SessionModelReaderTests()
    {
        Directory.CreateDirectory(Path.Combine(_configDir, "sessions"));
        Directory.CreateDirectory(Path.Combine(_configDir, "projects"));
    }

    public void Dispose() => Directory.Delete(_configDir, recursive: true);

    private static string AssistantLine(string model) =>
        $$$"""{"type":"assistant","message":{"model":"{{{model}}}","role":"assistant"}}""";

    private void WriteSession(int pid, string sessionId, string procStart = "1000")
    {
        string json = $$$"""{"pid":{{{pid}}},"sessionId":"{{{sessionId}}}","procStart":"{{{procStart}}}","kind":"interactive"}""";
        File.WriteAllText(Path.Combine(_configDir, "sessions", $"{pid}.json"), json);
    }

    private void WriteTranscript(string project, string sessionId, params string[] lines)
    {
        string dir = Path.Combine(_configDir, "projects", project);
        Directory.CreateDirectory(dir);
        File.WriteAllLines(Path.Combine(dir, $"{sessionId}.jsonl"), lines);
    }

    private static bool AllAlive(int pid, long? procStart) => true;

    [Fact]
    public void ReadActiveModelIds_OneModelPerLiveSession()
    {
        WriteSession(1, "s1");
        WriteSession(2, "s2");
        WriteTranscript("project-a", "s1", AssistantLine("claude-opus-5-5"));
        WriteTranscript("project-b", "s2", AssistantLine("claude-sonnet-5-5"));

        IReadOnlyList<string> ids = SessionModelReader.ReadActiveModelIds(_configDir, AllAlive);

        Assert.Equal(["claude-opus-5-5", "claude-sonnet-5-5"], ids.Order());
    }

    [Fact]
    public void ReadActiveModelIds_SkipsDeadSessions()
    {
        WriteSession(1, "s1");
        WriteSession(2, "s2");
        WriteTranscript("project-a", "s1", AssistantLine("claude-opus-5-5"));
        WriteTranscript("project-a", "s2", AssistantLine("claude-sonnet-5-5"));

        IReadOnlyList<string> ids = SessionModelReader.ReadActiveModelIds(_configDir, (pid, _) => pid == 1);

        Assert.Equal(["claude-opus-5-5"], ids);
    }

    [Fact]
    public void ReadActiveModelIds_PassesProcStartToAliveCheck()
    {
        WriteSession(7, "s1", procStart: "134405135183268651");
        WriteTranscript("project-a", "s1", AssistantLine("claude-opus-5-5"));
        long? seen = null;

        SessionModelReader.ReadActiveModelIds(_configDir, (_, procStart) =>
        {
            seen = procStart;
            return true;
        });

        Assert.Equal(134405135183268651L, seen);
    }

    [Fact]
    public void ReadActiveModelIds_SessionWithoutTranscriptOrReply_IsSkipped()
    {
        WriteSession(1, "fresh");
        WriteSession(2, "noreply");
        WriteTranscript("project-a", "noreply", """{"type":"user","message":{"role":"user","content":"hi"}}""");

        Assert.Empty(SessionModelReader.ReadActiveModelIds(_configDir, AllAlive));
    }

    [Fact]
    public void ReadActiveModelIds_IgnoresSubagentTranscriptsWithSameName()
    {
        WriteSession(1, "s1");
        WriteTranscript(Path.Combine("project-a", "nested"), "s1", AssistantLine("claude-haiku-5-5"));

        Assert.Empty(SessionModelReader.ReadActiveModelIds(_configDir, AllAlive));
    }

    [Fact]
    public void ReadActiveModelIds_BrokenOrUnsafeSessionFiles_AreSkipped()
    {
        File.WriteAllText(Path.Combine(_configDir, "sessions", "broken.json"), "{not json");
        WriteSession(1, "..");
        WriteSession(2, "s2");
        WriteTranscript("project-a", "s2", AssistantLine("claude-opus-5-5"));

        Assert.Equal(["claude-opus-5-5"], SessionModelReader.ReadActiveModelIds(_configDir, AllAlive));
    }

    [Fact]
    public void ReadActiveModelIds_MissingDirectories_ReturnsEmpty()
    {
        Assert.Empty(SessionModelReader.ReadActiveModelIds(Path.Combine(_configDir, "does-not-exist"), AllAlive));
    }
}
