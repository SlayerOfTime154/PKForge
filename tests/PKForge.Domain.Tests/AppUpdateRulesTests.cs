using PKForge.Domain;
using Xunit;

namespace PKForge.Domain.Tests;

public sealed class AppUpdateRulesTests
{
    [Theory]
    [InlineData("1.3.0", "v1.3.1", true)]
    [InlineData("1.3.0", "v1.10.0", true)]
    [InlineData("1.3.0", "v1.3.0", false)]
    [InlineData("1.3.0", "v1.2.9", false)]
    [InlineData("3.0.3", "v3.1.0", true)] // the 3.1 release, as a 3.0.3 install sees it
    [InlineData("3.1.0", "v3.0.3", false)]
    [InlineData("1.4.0", "v1.4.0-beta+build.1", false)]
    [InlineData("garbage", "v1.4.0", false)]
    public void ComparesStableReleaseTags(string installed, string candidate, bool expected) =>
        Assert.Equal(expected, AppUpdateRules.IsNewerVersion(installed, candidate));

    [Theory]
    [InlineData("sha256:BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD", true)]
    [InlineData("sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", true)]
    [InlineData("sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ae", false)]
    [InlineData("sha256:", false)]
    [InlineData(null, true)] // releases from before GitHub gave one
    [InlineData("", true)]
    [InlineData("sha3:00", true)] // not one PKForge can check
    public void ADownloadMustBeTheFileTheReleaseNames(string? digest, bool expected) =>
        Assert.Equal(expected, AppUpdateRules.IsReleasedFile(digest, System.Security.Cryptography.SHA256.HashData("abc"u8)));

    [Fact]
    public void SkippedReleaseDoesNotPromptButNewerReleaseDoes()
    {
        Assert.False(AppUpdateRules.ShouldPromptAutomatically("1.3.0", "1.3.1", "1.3.1"));
        Assert.True(AppUpdateRules.ShouldPromptAutomatically("1.3.0", "1.4.0", "1.3.1"));
        Assert.False(AppUpdateRules.ShouldPromptAutomatically("1.3.0", "1.3.0", ""));
    }
}
