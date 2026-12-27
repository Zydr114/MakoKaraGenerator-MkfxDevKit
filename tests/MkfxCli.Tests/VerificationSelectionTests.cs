using System.Text.Json.Nodes;
using MakoKaraGenerator.Core.Effects;
using MakoKaraGenerator.Core.Persistence;
using MakoKaraGenerator.MkfxCli.Cli;
using MakoKaraGenerator.MkfxCli.Commands;
using MakoKaraGenerator.MkfxCli.Verification;
using MakoKaraGenerator.Runtime.Hosting.Authoring;

namespace MakoKaraGenerator.MkfxCli.Tests;

public sealed class VerificationSelectionTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mkfx-selection-").FullName;
    public void Dispose() => Directory.Delete(_root, recursive: true);

    private async Task<EffectPackageDefinition> CreatePackage(string template = "material", string? region = null)
    {
        string dir = Path.Combine(_root, "Sample");
        Assert.Equal(0, InitCommand.Run([dir, "--template", template, "--flat", "--quiet"]));
        if (region != null)
        {
            string path = Path.Combine(dir, "manifest.json");
            var manifest = JsonNode.Parse(File.ReadAllText(path))!;
            manifest["exports"]![0]!["regions"] = new JsonArray(region);
            File.WriteAllText(path, manifest.ToJsonString());
        }
        return EffectPackageDefinition.Read(await EffectPackageStorage.ReadSupportedDirectoryAsync(dir));
    }

    [Theory]
    [InlineData(null, 10, "unsungFill")]
    [InlineData("fill", 2, "unsungFill")]
    [InlineData("stroke", 8, "stroke")]
    public async Task WorkshopDefaultAndAllSlotsRespectDeclaredRegions(string? region, int count, string first)
    {
        var definition = await CreatePackage(region: region);
        var sample = Assert.Single(MaterialSlotSelection.Workshop(definition, true, false, []));
        Assert.Equal(first, TemplateMaterialSlots.Name(sample.Slot!.Value));
        var all = MaterialSlotSelection.Workshop(definition, true, true, []);
        Assert.Equal(count, all.Count);
        Assert.Equal(ScriptSampleBuilder.MaterialSlots(sample.Configuration), all.Select(s => s.Slot!.Value));
    }

    [Fact]
    public async Task WorkshopRepeatedOptionsExpandAndDeduplicateWithoutCombiningSlots()
    {
        var definition = await CreatePackage();
        var samples = MaterialSlotSelection.Workshop(definition, false, false, ["fill, sungStroke2", "stroke", "sungFill"]);
        Assert.Equal(["unsungFill", "sungFill", "sungStroke2", "stroke"],
            samples.Select(s => TemplateMaterialSlots.Name(s.Slot!.Value)));
    }

    [Fact]
    public async Task WorkshopRejectsConflictingUnknownEmptyAndUnsupportedSelectors()
    {
        var definition = await CreatePackage(region: "fill");
        Assert.Throws<CliUsageException>(() => MaterialSlotSelection.Workshop(definition, false, true, ["fill"]));
        foreach (string selector in new[] { "stroke", "", "sungFill,", "fill,noSuchSlot", "0" })
            Assert.Throws<CliUsageException>(() => MaterialSlotSelection.Workshop(definition, false, false, [selector]));
    }

    [Fact]
    public async Task WorkshopNonMaterialsRunOncePerExportWithoutPretendingToValidateASlot()
    {
        var definition = await CreatePackage("hybrid");
        Assert.Null(Assert.Single(MaterialSlotSelection.Workshop(definition, false, false, [])).Slot);
        var samples = MaterialSlotSelection.Workshop(definition, true, false, []);
        Assert.Equal(definition.Exports.Length, samples.Count);
        Assert.All(samples, sample => Assert.Null(sample.Slot));
        Assert.Throws<CliUsageException>(() => MaterialSlotSelection.Workshop(definition, true, true, []));
        Assert.Throws<CliUsageException>(() => MaterialSlotSelection.Workshop(definition, true, false, ["sungFill"]));
    }

    [Fact]
    public async Task WorkshopFlagsRequireWorkshop()
    {
        await CreatePackage();
        foreach (string option in new[] { "--all-exports", "--all-material-slots", "--material-slot=stroke" })
            await Assert.ThrowsAsync<CliUsageException>(() =>
                VerifyCommand.RunAsync([Path.Combine(_root, "Sample"), option], CancellationToken.None));
    }
}
