using System;
using System.IO;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.UI;
using DarkSpace.Core.Versioning;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Проверки единого источника версии и правил SemVer.
/// </summary>
public sealed class GameVersionTests
{
    [Theory]
    [InlineData("0.3.0", 0, 3, 0, "", "")]
    [InlineData("v0.3.0", 0, 3, 0, "", "")]
    [InlineData("1.2.3-alpha.1", 1, 2, 3, "alpha.1", "")]
    [InlineData("1.2.3-rc.1+abc123", 1, 2, 3, "rc.1", "abc123")]
    [InlineData("10.20.30", 10, 20, 30, "", "")]
    public void TryParse_ValidSemVer(string raw, int major, int minor, int patch, string pre, string meta)
    {
        Assert.True(GameVersion.TryParse(raw, out SemanticVersion version));
        Assert.Equal(major, version.Major);
        Assert.Equal(minor, version.Minor);
        Assert.Equal(patch, version.Patch);
        Assert.Equal(pre, version.Prerelease);
        Assert.Equal(meta, version.BuildMetadata);
        Assert.Equal(pre.Length > 0, version.IsPrerelease);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0.3")]
    [InlineData("0.3.0.1")]
    [InlineData("0.3.0-")]
    [InlineData("0.3.0+")]
    [InlineData("0.3.0-alpha..1")]
    [InlineData("0.3.0-alpha_1")]
    [InlineData("01.2.3")]
    [InlineData("1.02.3")]
    [InlineData("1.2.03")]
    public void TryParse_RejectsMalformedVersions(string raw)
    {
        Assert.False(GameVersion.TryParse(raw, out _));
    }

    [Fact]
    public void Compare_FollowsSemVerPrecedence()
    {
        Assert.True(GameVersion.Compare("0.2.2", "0.3.0") < 0);
        Assert.True(GameVersion.Compare("0.3.0", "0.3.0") == 0);
        Assert.True(GameVersion.Compare("0.3.0-alpha.1", "0.3.0") < 0);
        Assert.True(GameVersion.Compare("0.3.0-alpha.1", "0.3.0-beta.1") < 0);
        Assert.True(GameVersion.Compare("0.3.0+build1", "0.3.0+build2") == 0);
    }

    [Fact]
    public void Compare_ThrowsOnInvalidInput()
    {
        Assert.Throws<ArgumentException>(() => GameVersion.Compare("bad", "0.3.0"));
    }

    [Fact]
    public void Version_MatchesDeclaredPartsAndTag()
    {
        Assert.Equal(GameVersion.Version, $"{GameVersion.Major}.{GameVersion.Minor}.{GameVersion.Patch}");
        Assert.Equal("v" + GameVersion.Version, GameVersion.Tag);
        Assert.Equal(GameVersion.Tag, GameVersion.Badge);
        Assert.True(GameVersion.IsValid(GameVersion.Version));
        Assert.True(GameVersion.IsValid(GameVersion.Tag));
    }

    [Fact]
    public void ProjectGodotVersion_MatchesGameVersion()
    {
        string? root = TryFindRepositoryRoot();
        Assert.NotNull(root);
        string project = File.ReadAllText(Path.Combine(root!, "project.godot"));
        Assert.Contains("config/version=\"" + GameVersion.Version + "\"", project);
    }

    [Fact]
    public void WhatsNewDefaultVersion_MatchesGameVersion()
    {
        Assert.Equal(GameVersion.Version, WhatsNewCatalog.DefaultVersion);
    }

    [Fact]
    public void SnapshotSchema_MatchesDigestFormatVersion()
    {
        Assert.Equal(SnapshotDigest.FormatVersion, GameVersion.SnapshotSchema);
    }

    private static string? TryFindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "project.godot"))
                && Directory.Exists(Path.Combine(directory.FullName, "src")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}