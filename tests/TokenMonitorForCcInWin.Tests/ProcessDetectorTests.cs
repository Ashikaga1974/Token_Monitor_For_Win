using System.Runtime.Versioning;
using TokenMonitorForCcInWin.Core.Process;
using Xunit;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for classifying process command lines. Port of test_process_detection.
/// </summary>
[SupportedOSPlatform("windows")]
public class ProcessDetectorTests
{
    [Theory]
    [InlineData(@"C:\Users\x\.local\bin\claude.exe", true)]
    [InlineData(@"node.exe C:\Users\x\AppData\claude-code\cli.js", true)]
    [InlineData(@"C:\tools\something\anthropic.claude-code\ext.js", true)]
    public void IsClaudeCommandLine_ClaudeRelated_ReturnsTrue(string commandLine, bool expected)
    {
        Assert.Equal(expected, WmiClaudeProcessDetector.IsClaudeCommandLine(commandLine));
    }

    [Theory]
    [InlineData(@"C:\Windows\explorer.exe")]
    [InlineData(@"node.exe C:\projects\webapp\server.js")]
    [InlineData("")]
    [InlineData(null)]
    public void IsClaudeCommandLine_Unrelated_ReturnsFalse(string? commandLine)
    {
        Assert.False(WmiClaudeProcessDetector.IsClaudeCommandLine(commandLine));
    }

    [Fact]
    public void IsClaudeCommandLine_ExcludedMonitoringTool_ReturnsFalse()
    {
        // The monitoring tool itself must not count as an active session
        Assert.False(WmiClaudeProcessDetector.IsClaudeCommandLine(@"C:\apps\token-monitor\claude-watch.exe"));
    }

    [Fact]
    public void CountClaudeSessions_TwoNativeProcesses_ReturnsTwo()
    {
        string?[] commandLines =
        [
            @"C:\Users\x\.local\bin\claude.exe",
            @"C:\Users\x\AppData\Local\claude\versions\1.2.3\claude.exe --mcp",
            @"C:\Windows\explorer.exe",
        ];

        Assert.Equal(2, WmiClaudeProcessDetector.CountClaudeSessions(commandLines));
    }

    [Fact]
    public void CountClaudeSessions_VsCodeHelperProcesses_NotCounted()
    {
        // VS Code child processes (--type=) are not separate sessions, even with Claude in the path
        string?[] commandLines =
        [
            @"C:\Program Files\Microsoft VS Code\Code.exe --type=extensionHost ...anthropic.claude-code...",
            @"C:\Program Files\Microsoft VS Code\Code.exe --type=renderer",
            @"C:\Users\x\.local\bin\claude.exe",
        ];

        Assert.Equal(1, WmiClaudeProcessDetector.CountClaudeSessions(commandLines));
    }

    [Fact]
    public void CountClaudeSessions_NodeWrapperAndExcluded_CountsOnlyRealSession()
    {
        string?[] commandLines =
        [
            @"node.exe C:\Users\x\AppData\claude-code\cli.js",
            @"C:\apps\token-monitor\claude-watch.exe",
            null,
            "",
        ];

        Assert.Equal(1, WmiClaudeProcessDetector.CountClaudeSessions(commandLines));
    }
}
