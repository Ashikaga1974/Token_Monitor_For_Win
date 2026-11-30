using System.Security.Cryptography;
using System.Text;
using TokenMonitorForCcInWin.Core.Configuration;
using Xunit;

namespace TokenMonitorForCcInWin.Tests;

public sealed class RuntimeEnvironmentTests
{
    /// <summary>Bildet den Hash analog zur internen Logik, damit Tests ohne echte Firmenwerte auskommen.</summary>
    private static string Hash(string domain)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(domain.Trim().ToLowerInvariant()));
        return Convert.ToHexString(bytes);
    }

    [Fact]
    public void IsManagedHost_Null_IstFalse()
    {
        Assert.False(RuntimeEnvironment.IsManagedHost(null, new HashSet<string> { Hash("contoso") }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void IsManagedHost_LeerOderWhitespace_IstFalse(string domain)
    {
        Assert.False(RuntimeEnvironment.IsManagedHost(domain, new HashSet<string> { Hash("contoso") }));
    }

    [Fact]
    public void IsManagedHost_UnbekannteDomaene_IstFalse()
    {
        var managed = new HashSet<string> { Hash("contoso") };
        Assert.False(RuntimeEnvironment.IsManagedHost("WORKGROUP", managed));
    }

    [Fact]
    public void IsManagedHost_BekannteDomaene_IstTrue()
    {
        var managed = new HashSet<string> { Hash("contoso") };
        Assert.True(RuntimeEnvironment.IsManagedHost("contoso", managed));
    }

    [Theory]
    [InlineData("CONTOSO")]
    [InlineData("Contoso")]
    [InlineData("  contoso  ")]
    public void IsManagedHost_IgnoriertGrossschreibungUndRandLeerzeichen(string domain)
    {
        var managed = new HashSet<string> { Hash("contoso") };
        Assert.True(RuntimeEnvironment.IsManagedHost(domain, managed));
    }

    [Fact]
    public void IsManagedHost_LeereHashMenge_IstFalse()
    {
        Assert.False(RuntimeEnvironment.IsManagedHost("contoso", new HashSet<string>()));
    }
}
