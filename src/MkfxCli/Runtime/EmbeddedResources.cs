using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using MakoKaraGenerator.Rendering.Skia;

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
    {
        string assetsDir = Path.Combine(GetUserCacheRoot(), "assets");
        Directory.CreateDirectory(assetsDir);
        string target = Path.Combine(assetsDir, $"dark-stage-{width}x{height}-v1.png");
        if (File.Exists(target))
            return target;

        using var bitmap = new SkiaSharp.SKBitmap(new SkiaSharp.SKImageInfo(width, height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul));
        using (var canvas = new SkiaSharp.SKCanvas(bitmap))
        {
            using var bgPaint = new SkiaSharp.SKPaint
            {
                Shader = SkiaSharp.SKShader.CreateLinearGradient(
                    new SkiaSharp.SKPoint(0, 0),
                    new SkiaSharp.SKPoint(0, height),
                    [new SkiaSharp.SKColor(14, 18, 34), new SkiaSharp.SKColor(22, 31, 56), new SkiaSharp.SKColor(12, 16, 28)],
                    [0f, 0.55f, 1f],
                    SkiaSharp.SKShaderTileMode.Clamp),
            };
            canvas.DrawRect(0, 0, width, height, bgPaint);

            using var glowPaint = new SkiaSharp.SKPaint
            {
                Shader = SkiaSharp.SKShader.CreateRadialGradient(
                    new SkiaSharp.SKPoint(width * 0.5f, height * 0.42f),
                    Math.Max(width, height) * 0.52f,
                    [new SkiaSharp.SKColor(72, 118, 196, 56), new SkiaSharp.SKColor(140, 82, 168, 22), SkiaSharp.SKColors.Transparent],
                    [0f, 0.55f, 1f],
                    SkiaSharp.SKShaderTileMode.Clamp),
            };
            canvas.DrawRect(0, 0, width, height, glowPaint);

            // 细微舞台网格纹理，便于观察折射/玻璃/位移参考
            using var gridPaint = new SkiaSharp.SKPaint
            {
                Color = new SkiaSharp.SKColor(255, 255, 255, 11),
                StrokeWidth = 1,
                IsAntialias = false,
            };
            int step = Math.Max(40, width / 16);
            for (int x = step; x < width; x += step)
                canvas.DrawLine(x, 0, x, height, gridPaint);
            for (int y = step; y < height; y += step)
                canvas.DrawLine(0, y, width, y, gridPaint);
        }

        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllBytes(temp, png.ToArray());
        File.Move(temp, target, overwrite: true);
        return target;
    }

    internal static (string FamilyName, IReadOnlyList<ReadOnlyMemory<byte>> ExtraFonts) ResolveFont(string? fontOption, string fixturePreset)
    {
        ReadOnlyMemory<byte> embedded = GetEmbeddedFontBytes();
        if (string.IsNullOrWhiteSpace(fontOption) || string.Equals(fontOption, "embedded", StringComparison.OrdinalIgnoreCase))
        {
            return (GetDefaultEmbeddedFontFamily(fixturePreset), [embedded]);
        }

        if (File.Exists(fontOption))
        {
            byte[] customBytes = File.ReadAllBytes(fontOption);
            var families = SkiaTextLayoutEngine.ReadFixedFontFamilies(customBytes);
            string family = families.FirstOrDefault()
                ?? throw new InvalidDataException($"无法从字体文件读取字体族名：{fontOption}");
            // 用户指定字体优先，内嵌 Noto Serif CJK 作为兜底
            return (family, [customBytes, embedded]);
        }

        // 作为系统字体族名，仍携带内嵌字体兜底防止缺字
        return (fontOption, [embedded]);
    }
}
