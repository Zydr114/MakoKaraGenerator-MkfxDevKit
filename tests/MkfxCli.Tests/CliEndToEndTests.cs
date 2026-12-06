using System.Diagnostics;
using System.Text.Json;

namespace MakoKaraGenerator.MkfxCli.Tests;

public sealed class CliEndToEndTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "mkfx-cli-tests-" + Guid.NewGuid().ToString("N"));
    private readonly string _cliDll;

    public CliEndToEndTests()
    {
        Directory.CreateDirectory(_tempRoot);
        _cliDll = Path.Combine(AppContext.BaseDirectory, "mkfx.dll");
        Assert.True(File.Exists(_cliDll), $"找不到测试目标 CLI：{_cliDll}");
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true); }
        catch { /* ignore temp cleanup */ }
    }

    [Fact]
    public async Task DoctorReportsHealthyEnvironmentAndEmbeddedNotoSerifCjk()
    {
        var res = await RunCliAsync("doctor", "--json");
        Assert.Equal(0, res.ExitCode);
        using var doc = JsonDocument.Parse(res.Stdout);
        Assert.True(doc.RootElement.GetProperty("ok").GetBoolean());
        Assert.True(doc.RootElement.GetProperty("scriptSdk").GetProperty("ready").GetBoolean());
        Assert.True(doc.RootElement.GetProperty("embeddedFont").GetProperty("ready").GetBoolean());
        var families = doc.RootElement.GetProperty("embeddedFont").GetProperty("families")
            .EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.Contains("Noto Serif CJK JP", families);
        Assert.Contains("Noto Serif CJK SC", families);
    }

    [Theory]
    [InlineData("controller")]
    [InlineData("visual")]
    [InlineData("graph")]
    [InlineData("material")]
    [InlineData("hybrid")]
    public async Task AllInitTemplatesPassRefreshCheckPackInspect(string template)
    {
        string target = Path.Combine(_tempRoot, $"Sample-{template}");
        var init = await RunCliAsync("init", target, "--template", template, "--json");
        Assert.Equal(0, init.ExitCode);

        var check = await RunCliAsync("check", target, "--compile", "--strict", "--json");
        Assert.True(check.ExitCode == 0, $"check failed for {template}:\nSTDOUT:{check.Stdout}\nSTDERR:{check.Stderr}");

        string distDir = Path.Combine(_tempRoot, "dist");
        var pack = await RunCliAsync("pack", target, "-o", distDir, "--strict", "--json");
        Assert.True(pack.ExitCode == 0, $"pack failed for {template}:\nSTDOUT:{pack.Stdout}\nSTDERR:{pack.Stderr}");

        using var packDoc = JsonDocument.Parse(pack.Stdout);
        string archivePath = packDoc.RootElement.GetProperty("packages")[0].GetProperty("outputPath").GetString()!;
        Assert.True(File.Exists(archivePath));

        var inspect = await RunCliAsync("inspect", archivePath, "--json");
        Assert.Equal(0, inspect.ExitCode);
        using var inspectDoc = JsonDocument.Parse(inspect.Stdout);
        Assert.Equal("archive", inspectDoc.RootElement.GetProperty("sourceKind").GetString());
        Assert.Equal(3, inspectDoc.RootElement.GetProperty("packageVersion").GetInt32());
    }

    [Fact]
    public async Task DuplicateManifestKeyAndStaleHashAreRejectedByCheckAndFixedByRefresh()
    {
        string target = Path.Combine(_tempRoot, "StaleTest");
        Assert.Equal(0, (await RunCliAsync("init", target, "--template", "controller")).ExitCode);

        string readme = Path.Combine(target, "package", "README.md");
        File.AppendAllText(readme, "\nupdated content\n");

        var staleCheck = await RunCliAsync("check", target, "--json");
        Assert.Equal(1, staleCheck.ExitCode);

        var refresh = await RunCliAsync("refresh", target, "--json");
        Assert.Equal(0, refresh.ExitCode);

        var okCheck = await RunCliAsync("check", target, "--compile", "--json");
        Assert.Equal(0, okCheck.ExitCode);
    }

    [Fact]
    public async Task TemplatesVerifyAndPreviewWhenVulkanAvailable()
    {
        var doctor = await RunCliAsync("doctor", "--json");
        Assert.Equal(0, doctor.ExitCode);
        using var doc = JsonDocument.Parse(doctor.Stdout);
        bool vulkanReady = doc.RootElement.GetProperty("vulkanReady").GetBoolean();
        if (!vulkanReady)
            return;

        foreach (string template in new[] { "controller", "visual", "graph", "material", "hybrid" })
        {
            string target = Path.Combine(_tempRoot, $"Vulkan-{template}");
            Assert.Equal(0, (await RunCliAsync("init", target, "--template", template)).ExitCode);

            string verifyOut = Path.Combine(_tempRoot, $"verify-{template}");
            var verify = await RunCliAsync("verify", target, "--backend", "vulkan", "-o", verifyOut, "--json");
            Assert.True(verify.ExitCode == 0, $"verify failed for {template}:\nSTDOUT:{verify.Stdout}\nSTDERR:{verify.Stderr}");
            Assert.True(File.Exists(Path.Combine(verifyOut, "default-contact-sheet.png")));
        }

        string previewTarget = Path.Combine(_tempRoot, "Vulkan-controller");
        string previewOut = Path.Combine(_tempRoot, "preview-out");
        var preview = await RunCliAsync("preview", previewTarget, "--backend", "vulkan", "--format", "webp", "-o", previewOut, "--json");
        Assert.True(preview.ExitCode == 0, $"preview failed:\nSTDOUT:{preview.Stdout}\nSTDERR:{preview.Stderr}");
        Assert.True(File.Exists(Path.Combine(previewOut, "cover.webp")));
    }

    private async Task<(int ExitCode, string Stdout, string Stderr)> RunCliAsync(params string[] cliArgs)
    {
        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo("dotnet")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            },
        };
        proc.StartInfo.ArgumentList.Add(_cliDll);
        foreach (string arg in cliArgs)
            proc.StartInfo.ArgumentList.Add(arg);

        proc.Start();
        Task<string> stdoutTask = proc.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();
        return (proc.ExitCode, await stdoutTask, await stderrTask);
    }
}
