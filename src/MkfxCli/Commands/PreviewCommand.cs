using System.Globalization;
using MakoKaraGenerator.Core.Effects;
using MakoKaraGenerator.Core.Persistence;
using MakoKaraGenerator.Media;
using MakoKaraGenerator.MkfxCli.Cli;
using MakoKaraGenerator.MkfxCli.Preview;
using MakoKaraGenerator.MkfxCli.Runtime;
using MakoKaraGenerator.MkfxCli.Verification;
using MakoKaraGenerator.Rendering;
using MakoKaraGenerator.Runtime.Hosting;
using MakoKaraGenerator.Scripting;
using MakoKaraGenerator.Scripting.Compilation;

namespace MakoKaraGenerator.MkfxCli.Commands;

internal static class PreviewCommand
{
    private static readonly HashSet<string> Flags = ["transparent", "no-cover", "json", "quiet", "verbose", "help"];
    private static readonly HashSet<string> ValueOptions =
    [
        "scenario", "variant", "format", "size", "fps", "start", "duration",
        "cover-time", "background", "backend", "font", "ffmpeg", "output",
    ];

    internal static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        var parsed = ParsedArgs.Parse(args, Flags, ValueOptions,
            new Dictionary<string, string> { ["h"] = "help", ["q"] = "quiet", ["o"] = "output", ["f"] = "format" });
        if (parsed.HasFlag("help"))
        {
            Console.WriteLine("""
                用法：mkfx preview <效果包目录> [选项]

                渲染连续动画预览与静态封面，供人类验收把控并可直接作为官方市场展示素材。
                  --scenario <verify.json>       显式指定配置（省略时自动探测包旁 verify.json 或自动推导）
                  --variant <名称>                选择要预览的变体（默认取首个变体）
                  -f, --format <webm|mp4|webp|png-seq>  输出格式（默认 webm；webp/png-seq 无需 ffmpeg）
                  --size <WxH>                   画布尺寸（默认 640x360）
                  --fps <帧率>                    帧率（默认 30）
                  --start <时长>                  预览起点（如 1.8s / 1800ms，默认取 verify.json 或 1800ms）
                  --duration <时长>               预览时长（如 4.5s / 4500ms，默认取 verify.json 或 4200ms）
                  --cover-time <时长>             封面截图时刻（默认取 verify.json 或片段中点）
                  --no-cover                     生成视频时不额外输出 cover.webp
                  --background <预设|图片路径>     背景（默认 dark-stage；可选 neon-stage / sunset-stage / aurora-stage / sakura-stage / prism-studio / daylight-paper / checkerboard / solid / 图片路径）
                  --transparent                  透明背景渲染（视频仅 webm 支持 yuva420p，自动做反预乘）
                  --backend <vulkan|cpu>         渲染后端（默认 vulkan）
                  --font <路径|字体族名>          文件路径相对当前目录，或填系统族名、embedded
                  --ffmpeg <路径>                 指定 ffmpeg 可执行文件路径
                  -o, --output <目录>             输出目录（默认 ./out/<包名>/preview）
                  --json                         输出结构化 JSON 结果

                内置背景预设（也可在 verify.json 的 preview.background 中指定，避免市场预览单调）：
                  dark-stage       深蓝微渐变舞台底（通用默认）
                  neon-stage       深蓝紫交叉霓虹激光与散景环（别名 material-stage，适合金属/玻璃/电音赛博）
                  sunset-stage     暮紫至暖琥珀剧场光束（适合抒情/火焰/暖金高潮）
                  aurora-stage     深青流动极光与星尘（适合水波/冰晶/星尘/治愈系）
                  sakura-stage     靛蓝暮紫樱霞光圈（适合日系 OP/ED、樱花与柔光）
                  prism-studio     中性暗石墨棱镜色散测棚（零色偏，适合折射/色散/media.features）
                  daylight-paper   暖白至浅天蓝晨光纸底（浅色底，适合水墨/手写/深色描边）
                  checkerboard / solid / 任意本地图片路径
                """);
            return ExitCodes.Success;
        }

        if (parsed.Positionals.Count != 1)
            throw new CliUsageException("请指定一个效果包目录。用法：mkfx preview <效果包目录> [--format webm]");

        var output = new CliOutput(parsed.HasFlag("json"), parsed.HasFlag("quiet"), parsed.HasFlag("verbose"));
        var resolved = PackagePathResolver.ResolvePackageDirectory(parsed.Positionals[0], parsed.GetOption("scenario"));

        string format = (parsed.GetOption("format") ?? "webm").ToLowerInvariant();
        if (format is not ("webm" or "mp4" or "webp" or "png-seq"))
            throw new CliUsageException($"不支持的预览格式：{format}（支持 webm / mp4 / webp / png-seq）。");

        var (width, height) = ParseSize(parsed.GetOption("size") ?? "640x360");
        int fps = parsed.GetInt("fps") ?? 30;
        if (fps is < 1 or > 120)
            throw new CliUsageException($"fps 超出范围（1~120）：{fps}");

        bool transparent = parsed.HasFlag("transparent");
        bool noCover = parsed.HasFlag("no-cover");
        string backend = (parsed.GetOption("backend") ?? "vulkan").ToLowerInvariant();
        string? ffmpegPath = parsed.GetOption("ffmpeg");

        string outDir = Path.GetFullPath(parsed.GetOption("output")
            ?? Path.Combine(Directory.GetCurrentDirectory(), "out", resolved.DisplayName, "preview"));
        Directory.CreateDirectory(outDir);

        var contents = await EffectPackageStorage.ReadSupportedDirectoryAsync(resolved.PackageDir, cancellationToken: cancellationToken).ConfigureAwait(false);
        var definition = EffectPackageDefinition.Read(contents, cancellationToken);
        var config = resolved.ScenarioPath is not null
            ? VerifyConfigLoader.LoadFromFile(resolved.ScenarioPath, definition)
            : VerifyConfigLoader.BuildAutomatic(definition);

        string? variantName = parsed.GetOption("variant");
        var variant = variantName is null
            ? config.Variants[0]
            : config.Variants.FirstOrDefault(v => string.Equals(v.Name, variantName, StringComparison.Ordinal))
              ?? throw new CliUsageException($"找不到变体：{variantName}");

        long startMs = parsed.GetDurationMs("start") ?? variant.Preview?.StartMs ?? 1800L;
        long durationMs = parsed.GetDurationMs("duration") ?? variant.Preview?.DurationMs ?? 4200L;
        if (durationMs <= 0)
            throw new CliUsageException($"预览时长必须大于 0：{durationMs}ms");
        long coverMs = parsed.GetDurationMs("cover-time") ?? variant.Preview?.CoverMs ?? (startMs + durationMs / 2);
        string bgSpec = EmbeddedResources.ResolveBackgroundOption(parsed.GetOption("background"), config.BaseDirectory, output) ?? variant.Preview?.Background ?? "dark-stage";

        string preset = variant.PresetOverride ?? config.Fixture.Preset;
        string? cliFont = parsed.GetOption("font");
        string? fontOpt = cliFont ?? config.Fixture.Font;
        var font = EmbeddedResources.ResolveFont(fontOpt, preset, cliFont is null ? config.BaseDirectory : null);
        EmbeddedResources.ReportFont(font, output);
        var (fontFamily, extraFonts) = font;

        var baseline = FixtureFactory.CreateBaselineProject(config, variant, fontFamily,
            backgroundOverride: bgSpec, widthOverride: width, heightOverride: height, fpsOverride: fps);
        var project = FixtureFactory.ApplyVariant(baseline, contents, variant);

        string refsDir = EmbeddedResources.EnsureScriptRefsDirectory();
        string cacheDir = Path.Combine(EmbeddedResources.GetUserCacheRoot(), "script-cache");
        Directory.CreateDirectory(cacheDir);
        var compiler = new ScriptCompiler(refsDir, cacheDir);
        using var videos = new FfmpegVideoFrameProvider();

        using var spectrum = FixtureFactory.CreateSyntheticSpectrum(project);
        var snapshot = ProjectSnapshot.FromProject(project) with { AudioSpectrum = spectrum };
        var mediaPlan = ProjectMediaDependencyResolver.Resolve(
            snapshot.Effects, snapshot.StyleOverride, snapshot.Lyrics,
            snapshot.LyricPresentation, snapshot.PresetApplications);
        await using var media = mediaPlan.Dependencies.IsEmpty
            ? null
            : await MediaVerifyContext.CreateAsync(snapshot, mediaPlan, transparent, cancellationToken).ConfigureAwait(false);
        if (media is not null)
            snapshot = snapshot with { MediaFeatureInput = media.Input };

        var factory = new ProjectRenderSessionFactory(
            compiler, videos, renderBackend: backend, mediaBinding: media?.Binding,
            graphPixelChecks: false, extraFonts: extraFonts);

        await using var session = await factory.CreateAsync(snapshot, cancellationToken).ConfigureAwait(false);

        string? coverPath = null;
        string? videoPath = null;
        string? sequenceDir = null;
        int renderedFrames = 0;
        bool hadRuntimeError = false;

        // 仅需封面（format == webp）
        if (format == "webp")
        {
            long timeUs = coverMs * 1000L;
            var req = RenderRequest.At(snapshot, timeUs) with
            {
                Target = new() { PixelWidth = width, PixelHeight = height },
                Quality = RenderQuality.Final,
                TransparentBackground = transparent,
            };
            using var frame = await session.RenderAsync(req, cancellationToken).ConfigureAwait(false);
            hadRuntimeError |= frame.DiagnosticSnapshot.HasError;
            coverPath = Path.Combine(outDir, "cover.webp");
            FixtureFactory.WriteWebp(coverPath, width, height, frame.PixelMemory.ToArray());
            renderedFrames = 1;
        }
        else
        {
            int totalFrames = Math.Max(1, (int)Math.Round(durationMs * fps / 1000.0));
            int coverFrameIndex = Math.Clamp((int)Math.Round((coverMs - startMs) * fps / 1000.0), 0, totalFrames - 1);
            byte[]? coverPixels = null;

            output.Info($"[预览渲染] {resolved.DisplayName}/{variant.Name}  {width}x{height}@{fps}fps  {totalFrames} 帧 ({startMs}ms..{startMs + durationMs}ms)  format={format}  backend={backend}");

            if (format == "png-seq")
            {
                sequenceDir = Path.Combine(outDir, "frames");
                Directory.CreateDirectory(sequenceDir);
                for (int i = 0; i < totalFrames; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    long timeUs = startMs * 1000L + (long)i * 1_000_000L / fps;
                    var req = RenderRequest.At(snapshot, timeUs) with
                    {
                        Target = new() { PixelWidth = width, PixelHeight = height },
                        Quality = RenderQuality.Final,
                        TransparentBackground = transparent,
                    };
                    using var frame = await session.RenderAsync(req, cancellationToken).ConfigureAwait(false);
                    hadRuntimeError |= frame.DiagnosticSnapshot.HasError;
                    byte[] px = frame.PixelMemory.ToArray();
                    if (i == coverFrameIndex) coverPixels = px;
                    FixtureFactory.WritePng(Path.Combine(sequenceDir, $"frame-{i + 1:D4}.png"), width, height, px);
                    renderedFrames++;
                }
            }
            else
            {
                videoPath = Path.Combine(outDir, $"preview.{format}");
                byte[] straightBuffer = transparent ? new byte[width * height * 4] : [];
                await FfmpegPreviewExporter.EncodeVideoAsync(
                    ffmpegPath, videoPath, format, width, height, fps, transparent,
                    async (stdin, ct) =>
                    {
                        for (int i = 0; i < totalFrames; i++)
                        {
                            ct.ThrowIfCancellationRequested();
                            long timeUs = startMs * 1000L + (long)i * 1_000_000L / fps;
                            var req = RenderRequest.At(snapshot, timeUs) with
                            {
                                Target = new() { PixelWidth = width, PixelHeight = height },
                                Quality = RenderQuality.Final,
                                TransparentBackground = transparent,
                            };
                            using var frame = await session.RenderAsync(req, ct).ConfigureAwait(false);
                            hadRuntimeError |= frame.DiagnosticSnapshot.HasError;
                            var span = frame.PixelMemory.Span;
                            if (i == coverFrameIndex && !noCover)
                                coverPixels = span.ToArray();

                            if (transparent)
                            {
                                AlphaUnpremultiply.ToStraight(span, straightBuffer);
                                await stdin.WriteAsync(straightBuffer, ct).ConfigureAwait(false);
                            }
                            else
                            {
                                await stdin.WriteAsync(frame.PixelMemory, ct).ConfigureAwait(false);
                            }
                            renderedFrames++;
                        }
                    },
                    cancellationToken).ConfigureAwait(false);
            }

            if (!noCover && coverPixels is not null)
            {
                coverPath = Path.Combine(outDir, "cover.webp");
                FixtureFactory.WriteWebp(coverPath, width, height, coverPixels);
            }
        }

        long? videoSize = videoPath is not null && File.Exists(videoPath) ? new FileInfo(videoPath).Length : null;
        long? coverSize = coverPath is not null && File.Exists(coverPath) ? new FileInfo(coverPath).Length : null;

        if (output.JsonMode)
        {
            output.WriteJson(new
            {
                ok = !hadRuntimeError,
                packageId = contents.PackageId,
                variant = variant.Name,
                font = fontFamily,
                fontSource = font.Source,
                format,
                width,
                height,
                fps,
                transparent,
                renderedFrames,
                hadRuntimeError,
                videoPath,
                videoSizeBytes = videoSize,
                coverPath,
                coverSizeBytes = coverSize,
                sequenceDir,
            });
        }
        else
        {
            if (videoPath is not null)
                output.Info($"  视频 -> {videoPath} ({videoSize:N0} bytes)");
            if (coverPath is not null)
                output.Info($"  封面 -> {coverPath} ({coverSize:N0} bytes)");
            if (sequenceDir is not null)
                output.Info($"  帧序列 -> {sequenceDir} ({renderedFrames} 帧)");
            if (hadRuntimeError)
                output.Error("警告：预览渲染期间出现运行时 Error 诊断，请运行 mkfx verify 查看详情。");
        }

        return hadRuntimeError ? ExitCodes.ValidationFailed : ExitCodes.Success;
    }

    private static (int Width, int Height) ParseSize(string raw)
    {
        string[] parts = raw.ToLowerInvariant().Split('x');
        if (parts.Length != 2
            || !int.TryParse(parts[0], CultureInfo.InvariantCulture, out int w)
            || !int.TryParse(parts[1], CultureInfo.InvariantCulture, out int h)
            || w <= 0 || h <= 0)
        {
            throw new CliUsageException($"--size 格式无效：{raw}（示例：640x360 或 1280x720）。");
        }
        return (w, h);
    }
}
