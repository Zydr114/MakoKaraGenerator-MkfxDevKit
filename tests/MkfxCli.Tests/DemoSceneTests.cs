using MakoKaraGenerator.Core.Effects;
using MakoKaraGenerator.Core.Persistence;
using MakoKaraGenerator.Core.Projects;
using MakoKaraGenerator.MkfxCli.Cli;
using MakoKaraGenerator.MkfxCli.Commands;
using MakoKaraGenerator.MkfxCli.Runtime;
using MakoKaraGenerator.MkfxCli.Verification;

namespace MakoKaraGenerator.MkfxCli.Tests;

public sealed class DemoSceneTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mkfx-demo-").FullName;
    private string Sample => Path.Combine(_root, "Sample");
    public void Dispose() => Directory.Delete(_root, recursive: true);

    private async Task<EffectPackageDefinition> Init()
    {
        Assert.Equal(0, InitCommand.Run([Sample, "--quiet"]));
        return EffectPackageDefinition.Read(await EffectPackageStorage.ReadSupportedDirectoryAsync(Path.Combine(Sample, "package")));
    }

    [Fact]
    public void TimedKasugaLyricsKeepTokenAndRubyOffsetsWithinEachLayout()
    {
        var pair = DemoScene.Lines("double", true);
        Assert.Equal(["この手引く先", "私を連れて行く"], pair.Select(l => l.Text));
        Assert.Equal(2_000_000, pair[0].Time!.Value.StartUs);
        Assert.Equal(2_470_000, pair[0].Tokens[0].Time!.Value.EndUs);
        Assert.Equal(4_460_000, pair[0].Time!.Value.EndUs);
        Assert.Equal(4_460_000, pair[1].Time!.Value.StartUs);
        Assert.Equal(7_370_000, pair[1].Time!.Value.EndUs);
        var ruby = pair[1].RubyAnnotations[0];
        Assert.Equal(pair[1].Tokens[0].Id, ruby.BaseTokenId);
        Assert.Equal(["わ", "た", "し"], ruby.Segments.Select(s => s.Text));
        Assert.Equal([4_460_000L, 4_670_000L, 4_900_000L], ruby.Segments.Select(s => s.Time!.Value.StartUs));
        Assert.Equal(5_230_000, ruby.Segments[^1].Time!.Value.EndUs);

        var line = Assert.Single(DemoScene.Lines("single", true));
        Assert.Equal("鳥よ 鳥よ 翼持つものよ。", line.Text);
        Assert.Equal(2_000_000, line.Time!.Value.StartUs);
        Assert.Equal(2_560_000, line.RubyAnnotations[0].Segments[1].Time!.Value.StartUs);
        Assert.Equal(7_820_000, line.Tokens[^1].Time!.Value.StartUs);
        var plain = Assert.Single(DemoScene.Lines("single", false));
        Assert.Empty(plain.RubyAnnotations);
        Assert.Equal(line.Tokens.ToArray(), plain.Tokens.ToArray());
    }

    [Fact]
    public async Task StarterStoresPreviewChoiceByPackageIdWithoutChangingVerificationOrOldScenarios()
    {
        var definition = await Init();
        string path = Path.Combine(Sample, "verify.json");
        var starter = VerifyConfigLoader.LoadFromFile(path, definition);
        Assert.Equal("midnight-silk", starter.Fixture.Background);
        string? chosen = starter.Variants[0].Preview?.Background;
        Assert.Equal("lagoon", chosen);
        string other = Path.Combine(_root, "Renamed");
        Assert.Equal(0, InitCommand.Run([other, "--id", "author.sample", "--template", "visual", "--quiet"]));
        var renamed = EffectPackageDefinition.Read(await EffectPackageStorage.ReadSupportedDirectoryAsync(Path.Combine(other, "package")));
        var second = VerifyConfigLoader.LoadFromFile(Path.Combine(other, "verify.json"), renamed);
        Assert.Equal(chosen, second.Variants[0].Preview?.Background);

        await File.WriteAllTextAsync(path, """
            { "fixture": { "background": "ember" }, "variants": [ { "name": "old" } ] }
            """);
        foreach (var config in new[] { VerifyConfigLoader.LoadFromFile(path, definition), VerifyConfigLoader.BuildAutomatic(definition) })
            Assert.Null(Assert.Single(DemoScene.Expand(config.Fixture, config.Variants[0], null, 0)).Preview?.Background);
    }

    [Fact]
    public void StarterChoicesReachAllLandscapesAndOnlyLandscapes()
    {
        var choices = Enumerable.Range(0, 512)
            .Select(i => BackgroundPresetRenderer.StarterPreview($"demo.sample-{i}")).Distinct();
        Assert.Equal(BackgroundPresetRenderer.Scenes.Select(scene => scene.Name).Order(), choices.Order());
    }

    public static IEnumerable<object[]> StarterScenes =>
        BackgroundPresetRenderer.Scenes.Select(scene => new object[] { scene.Name });

    [Theory]
    [MemberData(nameof(StarterScenes))]
    public void StarterScenesAreRepeatableAndCoverPortraitCanvases(string expected)
    {
        Assert.True(BackgroundPresetRenderer.TryNormalizePresetName(expected, out string name));
        using var bitmap = BackgroundPresetRenderer.RenderBitmap(name, 89, 131);
        Assert.Equal((89, 131), (bitmap.Width, bitmap.Height));
        Assert.DoesNotContain(bitmap.Pixels, pixel => pixel.Alpha != 255);
        using var second = BackgroundPresetRenderer.RenderBitmap(name, 89, 131);
        Assert.True(bitmap.GetPixelSpan().SequenceEqual(second.GetPixelSpan()));
    }

    [Fact]
    public async Task AutomaticAndStarterScenariosSelectStaggeredDoubleAndCoverEachExit()
    {
        var definition = await Init();
        var starter = VerifyConfigLoader.LoadFromFile(Path.Combine(Sample, "verify.json"), definition);
        foreach (var config in new[] { starter, VerifyConfigLoader.BuildAutomatic(definition) })
        {
            var variant = config.Variants[0];
            Assert.Equal("tori", config.Fixture.Preset);
            Assert.Equal("midnight-silk", config.Fixture.Background);
            Assert.Equal("double", Assert.Single(DemoScene.Expand(config.Fixture, variant, null, 0)).Layout);
            const long exit = 700_000;
            var scenes = DemoScene.Expand(config.Fixture, variant, "both", exit);
            Assert.Equal(["double", "single"], scenes.Select(s => s.Layout));
            foreach (var scene in scenes)
            {
                var project = FixtureFactory.CreateBaselineProject(config, scene, "test", "solid");
                var lines = project.Lyrics.Branches[0].Lines;
                var profile = Assert.IsType<SlotSequenceAnimationProfile>(project.LyricPresentation.Branches[0].SlotSequenceProfile);
                long end = lines[^1].Time!.Value.EndUs;
                Assert.InRange(scene.TimesUs[^1], end, end + exit - 1);
                Assert.True((scene.Preview!.StartMs + scene.Preview.DurationMs) * 1000 >= end + exit);
                var visible = SlotSequenceAnimationScheduler.Sample(lines, scene.Preview.CoverMs!.Value * 1000, profile);
                Assert.All(lines, l => Assert.NotEmpty(l.RubyAnnotations));
                if (scene.Layout == "double")
                {
                    Assert.Equal([0, 1], visible.Select(x => x.SlotIndex));
                    var top = profile.Slots[0].Placement;
                    var bottom = profile.Slots[1].Placement;
                    Assert.True(top.Position.X < bottom.Position.X && top.Position.Y < bottom.Position.Y);
                }
                else
                {
                    Assert.Single(visible);
                    Assert.Equal(ScenePlacement.Default, Assert.Single(profile.Slots).Placement);
                }
            }
        }
    }

    [Fact]
    public async Task ExtraRubySceneSamplesRealSegmentInteriorsInBothLayouts()
    {
        var config = VerifyConfigLoader.BuildAutomatic(await Init());
        var ruby = config.Variants[0] with { SampleRubySegments = true };
        foreach (var scene in DemoScene.Expand(config.Fixture, ruby, "both", 0))
        {
            var times = DemoScene.Lines(scene.Layout!, true).SelectMany(l => l.RubyAnnotations)
                .Where(r => r.Segments.Length > 1).SelectMany(r => r.Segments).Select(s => s.Time!.Value).ToArray();
            Assert.NotEmpty(times);
            Assert.Equal(times.Length, scene.TimesUs.Length);
            foreach (var time in times)
                Assert.Contains(scene.TimesUs, t => time.StartUs < t && t < time.EndUs);
        }
    }

    [Fact]
    public async Task SceneOverridesKeepExplicitTimingAndCustomOrLegacyLyrics()
    {
        var definition = await Init();
        string path = Path.Combine(Sample, "verify.json");
        await File.WriteAllTextAsync(path, """
            {
              "fixture": { "background": "solid", "layout": "single", "customLines": [
                  { "text": "自定义", "startMs": 13000, "endMs": 17000 }
              ] },
              "variants": [
                { "name": "custom", "timesMs": [14800] },
                { "name": "legacy", "preset": "ja-standard" },
                { "name": "demo", "layout": "both", "ruby": false, "customLines": null,
                  "timesMs": [3500], "preview": { "startMs": 3000, "durationMs": 1000, "coverMs": 3600 } }
              ]
            }
            """);
        var config = VerifyConfigLoader.LoadFromFile(path, definition);
        var custom = Assert.Single(DemoScene.Expand(config.Fixture, config.Variants[0], null, 0));
        Assert.Equal("single", custom.Layout);
        var line = Assert.Single(FixtureFactory.CreateBaselineProject(config, custom, "test").Lyrics.Lines);
        Assert.Equal("自定义", line.Text);
        Assert.Equal(13_000_000, line.Time!.Value.StartUs);
        Assert.Equal(14_800_000, Assert.Single(custom.TimesUs));
        var legacy = Assert.Single(DemoScene.Expand(config.Fixture, config.Variants[1], null, 0));
        var oldLyrics = FixtureFactory.CreateBaselineProject(config, legacy, "test").Lyrics.Lines;
        Assert.Equal("朝の光浴びて", oldLyrics[0].Text);
        Assert.Equal(6, oldLyrics.Length);
        var demo = config.Variants[2];
        Assert.Equal(["double", "single"], DemoScene.Expand(config.Fixture, demo, null, 0).Select(v => v.Layout));
        var selected = Assert.Single(DemoScene.Expand(config.Fixture, demo, "double", 0));
        Assert.Equal(3_500_000, Assert.Single(selected.TimesUs));
        Assert.Equal(new PreviewSegmentConfig(3000, 1000, 3600, null), selected.Preview);
        Assert.All(FixtureFactory.CreateBaselineProject(config, selected, "test").Lyrics.Lines,
            l => Assert.Empty(l.RubyAnnotations));
    }

    [Theory]
    [InlineData("dark-stage", "midnight-silk")]
    [InlineData("aurora-stage", "tide")]
    [InlineData("sunset-stage", "ember")]
    [InlineData("sakura-stage", "halftone")]
    [InlineData("daylight-paper", "washi")]
    [InlineData("neon-stage", "optics")]
    [InlineData("material-stage", "optics")]
    [InlineData("prism-studio", "optics")]
    [InlineData("checkerboard", "optics")]
    public void LegacyBackgroundNamesResolveToNewTextures(string legacy, string expected)
    {
        Assert.True(BackgroundPresetRenderer.TryNormalizePresetName(legacy.ToUpperInvariant(), out string name));
        Assert.Equal(expected, name);
    }

    [Fact]
    public async Task InvalidLayoutOrDebugLayerFailsBeforeRendering()
    {
        await Init();
        foreach (string option in new[] { "--layout=triple", "--debug-layers=unknown", "--debug-layers=ruby," })
        {
            await Assert.ThrowsAsync<CliUsageException>(() => VerifyCommand.RunAsync([Sample, option], CancellationToken.None));
            await Assert.ThrowsAsync<CliUsageException>(() => PreviewCommand.RunAsync([Sample, option], CancellationToken.None));
        }
        await Assert.ThrowsAsync<CliUsageException>(() => VerifyCommand.RunAsync(
            [Sample, "--debug-overlay", "--no-images"], CancellationToken.None));
    }
}
