using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using MakoKaraGenerator.Rendering.Skia;
using MakoKaraGenerator.MkfxCli.Cli;

namespace MakoKaraGenerator.MkfxCli.Runtime;

internal static class EmbeddedResources
{
    private const string ScriptRefsBundleResource = "MkfxCli.Assets.script-refs-bundle.zip";
    private const string FontResource = "MkfxCli.Assets.NotoSerifCJK-Regular.ttc.br";
    private const string CheckerboardResource = "MkfxCli.Assets.color-checkerboard-640x480.png";

    private static readonly object FontLock = new();
    private static ReadOnlyMemory<byte>? _cachedFontBytes;
    private static IReadOnlyList<string>? _cachedFontFamilies;
    private static string? _cacheRootOverride;

    internal static void SetCacheRootOverride(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("缓存目录路径不能为空。", nameof(path));
        _cacheRootOverride = Path.GetFullPath(path);
    }

    internal static string GetUserCacheRoot()
    {
        if (!string.IsNullOrWhiteSpace(_cacheRootOverride))
            return _cacheRootOverride;

        string? mkfxCache = Environment.GetEnvironmentVariable("MKFX_CACHE_DIR");
        if (!string.IsNullOrWhiteSpace(mkfxCache))
            return Path.GetFullPath(mkfxCache);

        if (OperatingSystem.IsWindows())
        {
            string? local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
            if (!string.IsNullOrWhiteSpace(local))
                return Path.Combine(local, "mkfx-cli");
        }
        else
        {
            string? xdg = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
            if (!string.IsNullOrWhiteSpace(xdg))
                return Path.Combine(xdg, "mkfx-cli");
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(home))
                return Path.Combine(home, ".cache", "mkfx-cli");
        }
        return Path.Combine(Path.GetTempPath(), "mkfx-cli");
    }

    /// <summary>
    /// 解析脚本编译参考程序集目录（net10.0）。
    /// 若磁盘已有随包分发的 script-refs/net10.0 则优先复用；否则按内容哈希自动解包内嵌 ZIP 到缓存目录。
    /// </summary>
    internal static string EnsureScriptRefsDirectory()
    {
        string localRefs = Path.Combine(AppContext.BaseDirectory, "script-refs", "net10.0");
        string localSdk = Path.Combine(AppContext.BaseDirectory, "script-refs", "sdk", "MakoKaraGenerator.Scripting.Abstractions.dll");
#pragma warning disable IL3000 // 单文件部署下 Assembly.Location 为空，显式检查 localSdk 决定是否走内嵌解包
        bool hasSdkLocation = !string.IsNullOrWhiteSpace(typeof(MakoKaraGenerator.Scripting.TokenId).Assembly.Location);
#pragma warning restore IL3000
        if (Directory.Exists(localRefs) && File.Exists(Path.Combine(localRefs, "System.Runtime.dll"))
            && (hasSdkLocation || File.Exists(localSdk)))
        {
            return localRefs;
        }

        using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ScriptRefsBundleResource);
        if (stream is null)
            throw new InvalidOperationException($"内嵌资源缺失：{ScriptRefsBundleResource}");

        using MemoryStream buffer = new();
        stream.CopyTo(buffer);
        byte[] zipBytes = buffer.ToArray();
        string hash = Convert.ToHexStringLower(SHA256.HashData(zipBytes))[..16];

        string targetRoot = Path.Combine(GetUserCacheRoot(), "refs", hash);
        string readyMarker = Path.Combine(targetRoot, ".ready");
        string net10Dir = Path.Combine(targetRoot, "net10.0");
        if (File.Exists(readyMarker) && Directory.Exists(net10Dir))
            return net10Dir;

        string parent = Path.GetDirectoryName(targetRoot)!;
        Directory.CreateDirectory(parent);
        string staging = Path.Combine(parent, ".stage-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(staging);
            using (MemoryStream zipStream = new(zipBytes, writable: false))
            using (ZipArchive archive = new(zipStream, ZipArchiveMode.Read))
            {
                archive.ExtractToDirectory(staging, overwriteFiles: true);
            }
            File.WriteAllText(Path.Combine(staging, ".ready"), hash);
            try
            {
                Directory.Move(staging, targetRoot);
            }
            catch (IOException) when (File.Exists(readyMarker) && Directory.Exists(net10Dir))
            {
                // 并发进程已完成解包
            }
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                try { Directory.Delete(staging, recursive: true); }
                catch { /* ignore temp cleanup failure */ }
            }
        }

        return net10Dir;
    }

    /// <summary>获取内嵌的完整 Noto Serif CJK 字体字节（懒加载 + 进程内缓存）。</summary>
    internal static ReadOnlyMemory<byte> GetEmbeddedFontBytes()
    {
        lock (FontLock)
        {
            if (_cachedFontBytes is { } existing)
                return existing;

            using Stream? compressed = Assembly.GetExecutingAssembly().GetManifestResourceStream(FontResource);
            if (compressed is null)
                throw new InvalidOperationException($"内嵌字体资源缺失：{FontResource}");

            using BrotliStream brotli = new(compressed, CompressionMode.Decompress);
            using MemoryStream output = new();
            brotli.CopyTo(output);
            _cachedFontBytes = output.ToArray();
            return _cachedFontBytes.Value;
        }
    }

    internal static IReadOnlyList<string> GetEmbeddedFontFamilies()
    {
        lock (FontLock)
        {
            if (_cachedFontFamilies is not null)
                return _cachedFontFamilies;
            _cachedFontFamilies = SkiaTextLayoutEngine.ReadFixedFontFamilies(GetEmbeddedFontBytes());
            return _cachedFontFamilies;
        }
    }

    internal static string GetDefaultEmbeddedFontFamily(string preset)
    {
        var families = GetEmbeddedFontFamilies();
        string preferred = preset.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? "Noto Serif CJK SC"
            : "Noto Serif CJK JP";
        return families.FirstOrDefault(f => string.Equals(f, preferred, StringComparison.OrdinalIgnoreCase))
            ?? families.FirstOrDefault()
            ?? "Noto Serif CJK JP";
    }

    /// <summary>确保默认彩色棋盘格测试背景 PNG 落盘到用户缓存目录并返回路径。</summary>
    internal static string EnsureCheckerboardBackgroundPath()
    {
        using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(CheckerboardResource);
        if (stream is null)
            throw new InvalidOperationException($"内嵌背景资源缺失：{CheckerboardResource}");

        using MemoryStream buffer = new();
        stream.CopyTo(buffer);
        byte[] bytes = buffer.ToArray();
        string hash = Convert.ToHexStringLower(SHA256.HashData(bytes))[..12];

        string assetsDir = Path.Combine(GetUserCacheRoot(), "assets");
        Directory.CreateDirectory(assetsDir);
        string target = Path.Combine(assetsDir, $"color-checkerboard-640x480-{hash}.png");
        if (!File.Exists(target))
        {
            string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, target, overwrite: true);
        }
        return target;
    }

    /// <summary>生成确定性的深色舞台渐变测试背景 PNG（适合人眼审美验收与市场预览）。</summary>
    internal static string EnsureDarkStageBackgroundPath(int width, int height)
        => BackgroundPresetRenderer.EnsurePresetPath("dark-stage", width, height);

    /// <summary>按内置背景预设名称（不区分大小写，支持 material-stage 别名）生成确定性背景 PNG 并返回路径。</summary>
    internal static bool TryEnsurePresetBackgroundPath(string spec, int width, int height, out string path)
    {
        if (BackgroundPresetRenderer.TryNormalizePresetName(spec, out string canonical))
        {
            path = BackgroundPresetRenderer.EnsurePresetPath(canonical, width, height);
            return true;
        }
        path = string.Empty;
        return false;
    }

    internal sealed record FontSource(string Kind, string? Path = null, IReadOnlyList<string>? Families = null, string? Warning = null);
    internal sealed record ResolvedFont(string FamilyName, IReadOnlyList<ReadOnlyMemory<byte>> ExtraFonts, FontSource Source)
    {
        public void Deconstruct(out string familyName, out IReadOnlyList<ReadOnlyMemory<byte>> extraFonts)
            => (familyName, extraFonts) = (FamilyName, ExtraFonts);
    }

    // 场景字体优先以配置目录为基准，旧场景依赖工作目录时给出可追溯的兼容提示。
    internal static ResolvedFont ResolveFont(string? fontOption, string fixturePreset, string? scenarioDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(fontOption) || string.Equals(fontOption, "embedded", StringComparison.OrdinalIgnoreCase))
            return new(GetDefaultEmbeddedFontFamily(fixturePreset), [GetEmbeddedFontBytes()], new("embedded"));

        var (path, warning) = ResolveFile(fontOption, scenarioDirectory, Directory.GetCurrentDirectory());
        if (!File.Exists(path))
        {
            if (Path.IsPathRooted(fontOption) || fontOption.IndexOfAny(['/', '\\']) >= 0
                || Path.GetExtension(fontOption).ToLowerInvariant() is ".otf" or ".ttf" or ".ttc" or ".otc" or ".woff" or ".woff2")
                throw new CliUsageException($"找不到字体文件 {path}。请检查配置目录和当前目录，或使用绝对路径。");
            return new(fontOption, [GetEmbeddedFontBytes()], new("family"));
        }

        try
        {
            byte[] customBytes = File.ReadAllBytes(path);
            var families = SkiaTextLayoutEngine.ReadFixedFontFamilies(customBytes);
            string family = families.FirstOrDefault() ?? throw new InvalidDataException("没有可用字体族。");
            return new(family, [customBytes, GetEmbeddedFontBytes()], new("file", path, families, warning));
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            throw new CliUsageException($"无法加载字体文件 {path}。{error.Message}");
        }
    }

    internal static void ReportFont(ResolvedFont font, CliOutput output)
    {
        if (font.Source.Warning is { } warning) output.Error(warning);
        output.Info($"字体 {font.FamilyName}（{font.Source.Kind} {font.Source.Path}）");
        if (font.Source.Families is { Count: > 1 } families)
            output.Info($"字体集合默认采用首个字体族。可用字体族 {string.Join(", ", families)}");
    }

    // --background 与 --font 的显式相对路径都从当前目录开始。保留旧版相对配置目录的背景图。
    internal static string? ResolveBackgroundOption(string? option, string? scenarioDirectory, CliOutput output)
    {
        if (string.IsNullOrWhiteSpace(option) || option.ToLowerInvariant() is "none" or "solid" or "checkerboard"
            || BackgroundPresetRenderer.TryNormalizePresetName(option, out _)) return option;
        var (path, warning) = ResolveFile(option, Directory.GetCurrentDirectory(), scenarioDirectory);
        if (warning != null) output.Error(warning);
        if (!File.Exists(path)) throw new CliUsageException($"找不到背景图片 {path}");
        return path;
    }

    private static (string Path, string? Warning) ResolveFile(string input, string? preferred, string? legacy)
    {
        string path = Path.GetFullPath(input, preferred ?? Directory.GetCurrentDirectory());
        if (Path.IsPathRooted(input) || preferred == null || legacy == null) return (path, null);
        string fallback = Path.GetFullPath(input, legacy);
        if (string.Equals(path, fallback, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
            || !File.Exists(fallback)) return (path, null);
        return File.Exists(path)
            ? (path, $"警告：两个目录存在同名资源，采用 {path}，忽略 {fallback}。")
            : (fallback, $"警告：未找到 {path}，按旧版路径规则采用 {fallback}。请更新配置或使用绝对路径。");
    }
}
