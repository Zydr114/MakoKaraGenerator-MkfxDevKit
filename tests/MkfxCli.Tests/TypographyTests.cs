using System.Text.Json.Nodes;
using MakoKaraGenerator.Core.Effects;
using MakoKaraGenerator.Core.Persistence;
using MakoKaraGenerator.MkfxCli.Commands;
using MakoKaraGenerator.MkfxCli.Runtime;
using MakoKaraGenerator.MkfxCli.Verification;

namespace MakoKaraGenerator.MkfxCli.Tests;

public sealed class TypographyTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("mkfx-typography-");
    private string Package => Path.Combine(_temp.FullName, "Accent");

    public void Dispose() => _temp.Delete(true);

    private async Task<CheckCommand.PackageCheckResult> CheckAsync(JsonObject root)
    {
        await File.WriteAllTextAsync(Path.Combine(Package, "manifest.json"), root.ToJsonString());
        return await CheckCommand.CheckSingleAsync(PackagePathResolver.ResolvePackageDirectory(Package),
            compiler: null, strict: true, CancellationToken.None);
    }

    [Theory]
    [InlineData("cluster.font", "cluster")]
    [InlineData("token.typography", "baseToken")]
    public async Task TypographyRequiresAnExplicitOutputButNotOpacity(string capability, string target)
    {
        Assert.Equal(0, InitCommand.Run([Package, "--flat", "--quiet"]));
        var root = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(Package, "manifest.json")))!.AsObject();
        var outputs = root["exports"]![0]!["outputs"]!.AsArray();
        var write = outputs[1]!;
        write["target"] = target;
        root["requires"] = new JsonArray(capability, "typography.read");
        var missing = await CheckAsync(root);
        Assert.False(missing.Ok);
        Assert.Contains(missing.Errors, error => error.Contains(capability) && error.Contains("StyleModulation/" + target));
        write["requires"] = new JsonArray(capability);
        var correct = await CheckAsync(root);
        Assert.True(correct.Ok, string.Join('\n', correct.Errors));
        var definition = EffectPackageDefinition.Read(await EffectPackageStorage.ReadSupportedDirectoryAsync(Package));
        Assert.Contains(VerifyConfigLoader.BuildAutomatic(definition).Variants, v => v.SampleRubySegments);
    }

    [Fact]
    public void TypographyAndPureHelpersAreDiscoverableFromTheCompiledSdk()
    {
        var index = new SdkApiIndex();
        ApiContract Contract(string query)
        {
            var method = index.Describe(Assert.Single(index.Search(query, true).Results));
            return Assert.IsType<ApiContract>(ApiContracts.Lookup(method.DeclaringType, method.Name, method.Signature));
        }
        var read = Contract("TextFrame.GetTypography");
        Assert.Equal(["typography.read"], read.Requires);
        Assert.Empty(read.Outputs);
        var write = Assert.Single(Contract("TypographyOutput.Set").Outputs);
        Assert.Equal("baseToken", write.Target);
        Assert.Equal(["token.typography"], write.Requires);
        Assert.Equal(["cluster.font"], Assert.Single(Contract("TextOutput.SetFontFamily").Outputs).Requires);
        Assert.Equal(["geometry.outline"], Contract("VisualFrame.TryGetDrawnOutline").Requires);
        Assert.Empty(Contract("TextGeometryIndex.GetClusterText").Requires);
        Assert.Empty(Contract("GlyphStroke.Expand").Requires);
        Assert.Empty(Contract("LineAnimationWindow.Fit").Requires);
        Assert.Empty(Contract("SectionMap<T>.ForLine").Requires);
        Assert.Empty(Contract("BeatClock.Phase").Requires);
        Assert.Empty(Contract("SingingEnvelope.Pulse").Requires);
    }
}
