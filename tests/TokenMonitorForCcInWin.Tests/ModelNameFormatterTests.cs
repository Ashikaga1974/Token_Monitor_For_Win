using TokenMonitorForCcInWin.Core.Calculation;
using Xunit;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for formatting model IDs as display names.
/// </summary>
public class ModelNameFormatterTests
{
    [Theory]
    [InlineData("claude-sonnet-5-5", "Sonnet 5.5")]
    [InlineData("claude-opus-4-8", "Opus 4.8")]
    [InlineData("claude-opus-5-5", "Opus 5.5")]
    [InlineData("claude-haiku-5-5", "Haiku 5.5")]
    [InlineData("claude-fable-5-2", "Fable 5.2")]
    [InlineData("claude-opus-4", "Opus 4")]
    public void FormatDisplayName_NameThenVersion_JoinsVersionWithDot(string id, string expected)
    {
        Assert.Equal(expected, ModelNameFormatter.FormatDisplayName(id));
    }

    [Theory]
    [InlineData("claude-3-5-haiku", "Haiku 3.5")]
    [InlineData("claude-3-7-sonnet-20250219", "Sonnet 3.7")]
    [InlineData("claude-3-opus", "Opus 3")]
    public void FormatDisplayName_LegacyVersionFirst_MovesVersionBehindName(string id, string expected)
    {
        Assert.Equal(expected, ModelNameFormatter.FormatDisplayName(id));
    }

    [Theory]
    [InlineData("claude-sonnet-4-5-20250929", "Sonnet 4.5")]
    [InlineData("claude-opus-5-5[1m]", "Opus 5.5")]
    [InlineData("  Claude-Opus-5-5  ", "Opus 5.5")]
    public void FormatDisplayName_StripsDateContextSuffixAndCase(string id, string expected)
    {
        Assert.Equal(expected, ModelNameFormatter.FormatDisplayName(id));
    }

    [Fact]
    public void FormatDisplayName_UnknownModel_StripsPrefixAndDateSuffix()
    {
        // The "claude-" prefix and the 8-digit date are removed, the parts are capitalized
        Assert.Equal("Foo Bar", ModelNameFormatter.FormatDisplayName("claude-foo-bar-20250101"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FormatDisplayName_Empty_ReturnsEmpty(string? id)
    {
        Assert.Equal(string.Empty, ModelNameFormatter.FormatDisplayName(id));
    }
}
