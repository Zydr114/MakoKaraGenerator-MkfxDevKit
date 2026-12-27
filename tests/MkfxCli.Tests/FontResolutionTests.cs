using MakoKaraGenerator.MkfxCli.Cli;
using MakoKaraGenerator.MkfxCli.Runtime;

namespace MakoKaraGenerator.MkfxCli.Tests;

public sealed class FontResolutionTests : IDisposable
{
    private readonly string _scenario = Directory.CreateTempSubdirectory("mkfx-font-").FullName;
    public void Dispose() => Directory.Delete(_scenario, recursive: true);

    [Fact]
    public void ScenarioResolvesCollectionLocallyAndReportsChosenFamily()
    {
        string file = Path.Combine(_scenario, "sample.ttc");
        File.WriteAllBytes(file, EmbeddedResources.GetEmbeddedFontBytes().Span);
        var font = EmbeddedResources.ResolveFont("sample.ttc", "zh-workshop", _scenario);
        Assert.Equal("file", font.Source.Kind);
        Assert.Equal(file, font.Source.Path);
        Assert.Null(font.Source.Warning);
        Assert.Equal(EmbeddedResources.GetEmbeddedFontFamilies(), font.Source.Families);
        Assert.Equal(font.Source.Families![0], font.FamilyName);
        Assert.Equal(2, font.ExtraFonts.Count);
        Assert.Equal(font.FamilyName, EmbeddedResources.ResolveFont(file, "ja-standard").FamilyName);
    }

    [Fact]
    public void WorkingDirectoryFallbackIsVisibleAndConflictsPreferScenario()
    {
        string name = Guid.NewGuid().ToString("N") + ".ttc";
        string file = Path.GetFullPath(name);
        try
        {
            File.WriteAllBytes(file, EmbeddedResources.GetEmbeddedFontBytes().Span);
            var old = EmbeddedResources.ResolveFont(name, "zh-workshop", _scenario);
            Assert.Equal(file, old.Source.Path);
            Assert.NotNull(old.Source.Warning);
            string local = Path.Combine(_scenario, name);
            File.Copy(file, local);
            var current = EmbeddedResources.ResolveFont(name, "zh-workshop", _scenario);
            Assert.Equal(local, current.Source.Path);
            Assert.NotNull(current.Source.Warning);
            Assert.Equal(file, EmbeddedResources.ResolveFont(name, "zh-workshop").Source.Path);
            Assert.Equal(file, EmbeddedResources.ResolveBackgroundOption(name, _scenario, new(false, true, false)));
        }
        finally { File.Delete(file); }
    }

    [Theory]
    [InlineData("missing.TTF")]
    [InlineData("./missing")]
    [InlineData("missing/font.ttc")]
    [InlineData("missing.otf")]
    public void ExplicitMissingPathCannotBecomeFamily(string name)
        => Assert.Throws<CliUsageException>(() => EmbeddedResources.ResolveFont(name, "ja-standard", _scenario));

    [Fact]
    public void InvalidFileFailsAndFamiliesAndEmbeddedRemainSupported()
    {
        File.WriteAllText(Path.Combine(_scenario, "bad.ttf"), "not a font");
        Assert.Throws<CliUsageException>(() => EmbeddedResources.ResolveFont("bad.ttf", "ja-standard", _scenario));
        var family = EmbeddedResources.ResolveFont("Noto Sans CJK SC", "zh-workshop", _scenario);
        Assert.Equal("family", family.Source.Kind);
        Assert.Equal("Noto Sans CJK SC", family.FamilyName);
        Assert.Equal("Noto Serif CJK SC", EmbeddedResources.ResolveFont("embedded", "zh-workshop").FamilyName);
        Assert.Equal("Noto Serif CJK JP", EmbeddedResources.ResolveFont(null, "ja-ruby").FamilyName);
    }
}
