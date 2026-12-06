using SkiaSharp;

namespace MakoKaraGenerator.MkfxCli.Runtime;

/// <summary>
/// 程序化确定性内置背景预设渲染器（SkiaSharp 原生分辨率渲染 + 缓存落盘），
/// 为 mkfx verify / mkfx preview 提供多种审美与光学验证背景且零单文件体积膨胀。
/// </summary>
internal static class BackgroundPresetRenderer
{
    private const string CacheVersion = "v1";

    internal sealed record BackgroundPresetInfo(string Name, string Description, string RecommendedFor);

    internal static readonly IReadOnlyList<BackgroundPresetInfo> Presets =
    [
        new("dark-stage", "深蓝微渐变舞台底与细网格", "通用默认预览、浅色辉光与粒子"),
        new("neon-stage", "深蓝紫夜舞台 + 细网格 + 交叉霓虹光束与散景光环", "金属箔反射、玻璃折射、电音/赛博/炫彩高潮（别名 material-stage）"),
        new("sunset-stage", "暮紫酒红至暖琥珀渐变 + 暖金/珊瑚斜向光束与柔焦光斑", "抒情副歌、火焰、暖金流光与浪漫主题"),
        new("aurora-stage", "午夜深青底 + 流动极光丝带与星尘光晕", "水波、冰晶、星尘、空灵治愈系效果"),
        new("sakura-stage", "靛蓝暮紫过渡柔粉霞光 + 柔和斜光与散景光圈", "日系 OP/ED、樱花、柔光与抒情旋律"),
        new("prism-studio", "中性暗石墨棚底 + 高对比棱镜色散光带与精密参考网格", "客观检视色散、折射、毛玻璃与 media.features 色彩响应"),
        new("daylight-paper", "暖白至浅天蓝晨光纸感底 + 淡雅彩带与微细坐标线（浅色底）", "水墨、手写、深色描边与亮底可读性验证"),
    ];

    internal static bool TryNormalizePresetName(string raw, out string canonicalName)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            canonicalName = string.Empty;
            return false;
        }

        string lowered = raw.Trim().ToLowerInvariant();
        if (lowered == "material-stage")
        {
            canonicalName = "neon-stage";
            return true;
        }

        for (int i = 0; i < Presets.Count; i++)
        {
            if (string.Equals(Presets[i].Name, lowered, StringComparison.Ordinal))
            {
                canonicalName = lowered;
                return true;
            }
        }

        canonicalName = string.Empty;
        return false;
    }

    internal static string EnsurePresetPath(string canonicalName, int width, int height)
    {
        string assetsDir = Path.Combine(EmbeddedResources.GetUserCacheRoot(), "assets");
        Directory.CreateDirectory(assetsDir);
        string target = Path.Combine(assetsDir, $"{canonicalName}-{width}x{height}-{CacheVersion}.png");
        if (File.Exists(target))
            return target;

        using var bitmap = RenderBitmap(canonicalName, width, height);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllBytes(temp, png.ToArray());
        File.Move(temp, target, overwrite: true);
        return target;
    }

    internal static SKBitmap RenderBitmap(string canonicalName, int width, int height)
    {
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        switch (canonicalName)
        {
            case "dark-stage":
                DrawDarkStage(canvas, width, height);
                break;
            case "neon-stage":
                DrawNeonStage(canvas, width, height);
                break;
            case "sunset-stage":
                DrawSunsetStage(canvas, width, height);
                break;
            case "aurora-stage":
                DrawAuroraStage(canvas, width, height);
                break;
            case "sakura-stage":
                DrawSakuraStage(canvas, width, height);
                break;
            case "prism-studio":
                DrawPrismStudio(canvas, width, height);
                break;
            case "daylight-paper":
                DrawDaylightPaper(canvas, width, height);
                break;
            default:
                throw new ArgumentException($"未知内置背景预设：{canonicalName}", nameof(canonicalName));
        }
        return bitmap;
    }

    private static float Scale(int width, int height) => MathF.Min(width / 1280f, height / 720f);

    private static void DrawDarkStage(SKCanvas canvas, int width, int height)
    {
        using (var bgPaint = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0),
                new SKPoint(0, height),
                [new SKColor(14, 18, 34), new SKColor(22, 31, 56), new SKColor(12, 16, 28)],
                [0f, 0.55f, 1f],
                SKShaderTileMode.Clamp),
        })
        {
            canvas.DrawRect(0, 0, width, height, bgPaint);
        }

        DrawRadialGlow(canvas, width * 0.50f, height * 0.42f, MathF.Max(width, height) * 0.52f,
            [new SKColor(72, 118, 196, 56), new SKColor(140, 82, 168, 22), SKColors.Transparent],
            [0f, 0.55f, 1f]);

        DrawGrid(canvas, width, height, Math.Max(40, width / 16), new SKColor(255, 255, 255, 11));
    }

    private static void DrawNeonStage(SKCanvas canvas, int width, int height)
    {
        float s = Scale(width, height);

        // 深蓝紫舞台渐变底
        using (var bgPaint = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0),
                new SKPoint(width * 0.35f, height),
                [new SKColor(16, 24, 56), new SKColor(24, 30, 68), new SKColor(16, 15, 42)],
                [0f, 0.48f, 1f],
                SKShaderTileMode.Clamp),
        })
        {
            canvas.DrawRect(0, 0, width, height, bgPaint);
        }

        // 中部冷青与紫红环境氛围光
        DrawRadialGlow(canvas, width * 0.42f, height * 0.46f, MathF.Max(width, height) * 0.48f,
            [new SKColor(58, 136, 212, 48), new SKColor(110, 62, 178, 22), SKColors.Transparent],
            [0f, 0.55f, 1f]);
        DrawRadialGlow(canvas, width * 0.74f, height * 0.56f, MathF.Max(width, height) * 0.36f,
            [new SKColor(218, 154, 72, 34), new SKColor(186, 68, 146, 16), SKColors.Transparent],
            [0f, 0.55f, 1f]);

        // 细密坐标参考网格（兼顾折射与金属反射几何感）
        DrawGrid(canvas, width, height, Math.Max(32, (int)MathF.Round(width / 20f)), new SKColor(216, 232, 255, 20));

        // 5 条高对比交叉霓虹激光束（复刻并强化 material-stage 构图）
        DrawNeonBeam(canvas, width * -0.02f, height * -0.02f, width * 1.02f, height * 0.79f,
            new SKColor(255, 208, 108), new SKColor(255, 248, 218), 10.5f * s, 0.92f);
        DrawNeonBeam(canvas, width * -0.02f, height * 0.09f, width * 1.02f, height * 0.90f,
            new SKColor(255, 76, 168), new SKColor(255, 226, 242), 9.0f * s, 0.88f);
        DrawNeonBeam(canvas, width * -0.02f, height * 0.22f, width * 0.96f, height * 1.02f,
            new SKColor(46, 224, 255), new SKColor(225, 252, 255), 10.0f * s, 0.92f);
        DrawNeonBeam(canvas, width * -0.02f, height * 0.67f, width * 1.02f, height * 0.01f,
            new SKColor(138, 104, 255), new SKColor(232, 222, 255), 8.5f * s, 0.85f);
        DrawNeonBeam(canvas, width * 0.01f, height * 1.02f, width * 1.02f, height * 0.33f,
            new SKColor(68, 245, 198), new SKColor(224, 255, 246), 9.5f * s, 0.88f);

        // 柔和散景光环
        DrawBokehRing(canvas, width * 0.24f, height * 0.37f, 52f * s, 4.2f * s, new SKColor(62, 206, 255), 0.42f);
        DrawBokehRing(canvas, width * 0.35f, height * 0.47f, 24f * s, 3.0f * s, new SKColor(218, 232, 255), 0.48f);
        DrawBokehRing(canvas, width * 0.42f, height * 0.59f, 44f * s, 3.8f * s, new SKColor(255, 92, 178), 0.40f);
        DrawBokehRing(canvas, width * 0.49f, height * 0.49f, 26f * s, 3.0f * s, new SKColor(156, 184, 255), 0.42f);
        DrawBokehRing(canvas, width * 0.57f, height * 0.41f, 48f * s, 4.0f * s, new SKColor(82, 228, 214), 0.38f);
        DrawBokehRing(canvas, width * 0.62f, height * 0.52f, 24f * s, 3.0f * s, new SKColor(255, 212, 128), 0.44f);
        DrawBokehRing(canvas, width * 0.74f, height * 0.55f, 56f * s, 4.4f * s, new SKColor(255, 188, 98), 0.42f);

        DrawVignette(canvas, width, height, 118);
    }

    private static void DrawSunsetStage(SKCanvas canvas, int width, int height)
    {
        float s = Scale(width, height);

        // 深暮紫酒红至暖琥珀渐变
        using (var bgPaint = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0),
                new SKPoint(width * 0.25f, height),
                [new SKColor(24, 12, 34), new SKColor(54, 20, 42), new SKColor(44, 20, 22)],
                [0f, 0.52f, 1f],
                SKShaderTileMode.Clamp),
        })
        {
            canvas.DrawRect(0, 0, width, height, bgPaint);
        }

        // 夕阳暖金地平辉光 + 左上暮紫调
        DrawRadialGlow(canvas, width * 0.64f, height * 0.68f, MathF.Max(width, height) * 0.55f,
            [new SKColor(255, 134, 64, 68), new SKColor(224, 68, 108, 30), SKColors.Transparent],
            [0f, 0.52f, 1f]);
        DrawRadialGlow(canvas, width * 0.22f, height * 0.24f, MathF.Max(width, height) * 0.42f,
            [new SKColor(156, 56, 138, 42), SKColors.Transparent],
            [0f, 1f]);

        DrawGrid(canvas, width, height, Math.Max(36, (int)MathF.Round(width / 18f)), new SKColor(255, 226, 198, 15));

        // 4 条暖调剧场光线
        DrawNeonBeam(canvas, width * -0.02f, height * 0.14f, width * 1.02f, height * 0.86f,
            new SKColor(255, 186, 76), new SKColor(255, 245, 212), 11.0f * s, 0.88f);
        DrawNeonBeam(canvas, width * -0.02f, height * 0.84f, width * 1.02f, height * 0.14f,
            new SKColor(255, 92, 126), new SKColor(255, 226, 232), 9.5f * s, 0.84f);
        DrawNeonBeam(canvas, width * 0.14f, height * -0.02f, width * 1.02f, height * 0.58f,
            new SKColor(255, 134, 82), new SKColor(255, 236, 214), 8.0f * s, 0.72f);
        DrawNeonBeam(canvas, width * -0.02f, height * 0.50f, width * 0.88f, height * 1.02f,
            new SKColor(210, 74, 158), new SKColor(255, 218, 242), 8.0f * s, 0.68f);

        // 暖金与玫瑰散景光斑 + 光环
        DrawSoftOrb(canvas, width * 0.20f, height * 0.62f, 54f * s, new SKColor(255, 118, 136), 0.20f);
        DrawSoftOrb(canvas, width * 0.78f, height * 0.36f, 66f * s, new SKColor(255, 186, 86), 0.22f);
        DrawBokehRing(canvas, width * 0.28f, height * 0.38f, 42f * s, 3.6f * s, new SKColor(255, 198, 114), 0.42f);
        DrawBokehRing(canvas, width * 0.44f, height * 0.58f, 30f * s, 3.0f * s, new SKColor(255, 128, 156), 0.44f);
        DrawBokehRing(canvas, width * 0.58f, height * 0.46f, 52f * s, 4.0f * s, new SKColor(255, 166, 94), 0.38f);
        DrawBokehRing(canvas, width * 0.70f, height * 0.62f, 34f * s, 3.2f * s, new SKColor(255, 228, 170), 0.45f);
        DrawBokehRing(canvas, width * 0.82f, height * 0.48f, 22f * s, 2.6f * s, new SKColor(255, 146, 178), 0.40f);

        DrawVignette(canvas, width, height, 115);
    }

    private static void DrawAuroraStage(SKCanvas canvas, int width, int height)
    {
        float s = Scale(width, height);

        // 深渊午夜青底
        using (var bgPaint = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0),
                new SKPoint(0, height),
                [new SKColor(7, 18, 32), new SKColor(10, 34, 52), new SKColor(7, 16, 30)],
                [0f, 0.50f, 1f],
                SKShaderTileMode.Clamp),
        })
        {
            canvas.DrawRect(0, 0, width, height, bgPaint);
        }

        DrawRadialGlow(canvas, width * 0.34f, height * 0.34f, MathF.Max(width, height) * 0.52f,
            [new SKColor(42, 214, 186, 52), new SKColor(42, 132, 220, 24), SKColors.Transparent],
            [0f, 0.55f, 1f]);
        DrawRadialGlow(canvas, width * 0.72f, height * 0.44f, MathF.Max(width, height) * 0.46f,
            [new SKColor(120, 96, 242, 46), new SKColor(52, 190, 232, 20), SKColors.Transparent],
            [0f, 0.55f, 1f]);

        DrawGrid(canvas, width, height, Math.Max(36, (int)MathF.Round(width / 18f)), new SKColor(186, 246, 255, 14));

        // 3 条流动极光贝塞尔光带
        DrawAuroraRibbon(canvas, width, height, s,
            new SKPoint(-0.04f, 0.76f), new SKPoint(0.28f, 0.34f), new SKPoint(0.62f, 0.64f), new SKPoint(1.04f, 0.18f),
            new SKColor(44, 245, 198), new SKColor(58, 196, 255), 26f * s, 0.62f);
        DrawAuroraRibbon(canvas, width, height, s,
            new SKPoint(-0.04f, 0.44f), new SKPoint(0.32f, 0.68f), new SKPoint(0.68f, 0.24f), new SKPoint(1.04f, 0.56f),
            new SKColor(56, 174, 255), new SKColor(154, 108, 255), 22f * s, 0.56f);
        DrawAuroraRibbon(canvas, width, height, s,
            new SKPoint(-0.04f, 0.22f), new SKPoint(0.36f, 0.12f), new SKPoint(0.64f, 0.46f), new SKPoint(1.04f, 0.38f),
            new SKColor(126, 255, 228), new SKColor(186, 134, 255), 16f * s, 0.48f);

        // 冰晶散景环
        DrawBokehRing(canvas, width * 0.22f, height * 0.48f, 38f * s, 3.2f * s, new SKColor(76, 245, 214), 0.36f);
        DrawBokehRing(canvas, width * 0.46f, height * 0.36f, 46f * s, 3.6f * s, new SKColor(88, 202, 255), 0.34f);
        DrawBokehRing(canvas, width * 0.64f, height * 0.56f, 30f * s, 2.8f * s, new SKColor(172, 136, 255), 0.38f);
        DrawBokehRing(canvas, width * 0.80f, height * 0.32f, 40f * s, 3.2f * s, new SKColor(112, 238, 255), 0.34f);

        // 确定性星尘微光点
        ReadOnlySpan<(float X, float Y, float R, byte A)> stars =
        [
            (0.09f, 0.16f, 2.0f, 165), (0.17f, 0.29f, 1.5f, 130), (0.28f, 0.14f, 2.4f, 185),
            (0.39f, 0.24f, 1.6f, 140), (0.52f, 0.17f, 2.2f, 175), (0.61f, 0.28f, 1.5f, 135),
            (0.73f, 0.15f, 2.5f, 190), (0.86f, 0.22f, 1.8f, 155), (0.92f, 0.13f, 2.0f, 160),
            (0.14f, 0.78f, 1.6f, 125), (0.31f, 0.82f, 2.0f, 150), (0.54f, 0.76f, 1.5f, 130),
            (0.76f, 0.79f, 2.2f, 165), (0.89f, 0.72f, 1.7f, 145),
        ];
        foreach (var (sx, sy, sr, sa) in stars)
            DrawSoftOrb(canvas, width * sx, height * sy, sr * 3.8f * s, new SKColor(216, 250, 255), sa / 255f * 0.72f);

        DrawVignette(canvas, width, height, 112);
    }

    private static void DrawSakuraStage(SKCanvas canvas, int width, int height)
    {
        float s = Scale(width, height);

        // 靛蓝暮紫过渡柔霞紫粉
        using (var bgPaint = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0),
                new SKPoint(width, height),
                [new SKColor(20, 22, 48), new SKColor(42, 28, 62), new SKColor(34, 20, 44)],
                [0f, 0.55f, 1f],
                SKShaderTileMode.Clamp),
        })
        {
            canvas.DrawRect(0, 0, width, height, bgPaint);
        }

        // 右侧樱霞粉晕 + 左上暮蓝紫辉
        DrawRadialGlow(canvas, width * 0.70f, height * 0.44f, MathF.Max(width, height) * 0.50f,
            [new SKColor(255, 136, 186, 58), new SKColor(255, 186, 152, 24), SKColors.Transparent],
            [0f, 0.55f, 1f]);
        DrawRadialGlow(canvas, width * 0.24f, height * 0.34f, MathF.Max(width, height) * 0.45f,
            [new SKColor(116, 148, 255, 42), new SKColor(178, 112, 228, 20), SKColors.Transparent],
            [0f, 0.55f, 1f]);

        DrawGrid(canvas, width, height, Math.Max(36, (int)MathF.Round(width / 18f)), new SKColor(255, 224, 242, 13));

        // 3 条柔和丝绸感暮光束
        DrawNeonBeam(canvas, width * -0.02f, height * 0.26f, width * 1.02f, height * 0.80f,
            new SKColor(255, 136, 198), new SKColor(255, 236, 246), 11.5f * s, 0.74f);
        DrawNeonBeam(canvas, width * 0.04f, height * 1.02f, width * 1.02f, height * 0.16f,
            new SKColor(255, 196, 148), new SKColor(255, 246, 234), 10.0f * s, 0.68f);
        DrawNeonBeam(canvas, width * -0.02f, height * 0.74f, width * 0.90f, height * -0.02f,
            new SKColor(146, 168, 255), new SKColor(234, 240, 255), 9.0f * s, 0.64f);

        // 柔焦散景光环与抽象失焦樱瓣光斑
        DrawSoftOrb(canvas, width * 0.18f, height * 0.26f, 44f * s, new SKColor(255, 156, 206), 0.18f);
        DrawSoftOrb(canvas, width * 0.82f, height * 0.68f, 56f * s, new SKColor(255, 198, 168), 0.20f);
        DrawBokehRing(canvas, width * 0.26f, height * 0.52f, 44f * s, 3.6f * s, new SKColor(255, 168, 212), 0.42f);
        DrawBokehRing(canvas, width * 0.42f, height * 0.36f, 28f * s, 3.0f * s, new SKColor(255, 232, 244), 0.42f);
        DrawBokehRing(canvas, width * 0.56f, height * 0.58f, 50f * s, 3.8f * s, new SKColor(255, 204, 174), 0.38f);
        DrawBokehRing(canvas, width * 0.71f, height * 0.38f, 34f * s, 3.0f * s, new SKColor(186, 196, 255), 0.40f);

        ReadOnlySpan<(float X, float Y, float Rx, float Ry, float Angle, byte R, byte G, byte B, float Alpha)> petals =
        [
            (0.15f, 0.42f, 16f, 8f, -26f, 255, 176, 214, 0.26f),
            (0.34f, 0.68f, 12f, 6f, 34f, 255, 212, 230, 0.24f),
            (0.62f, 0.26f, 15f, 7f, -40f, 255, 192, 222, 0.24f),
            (0.79f, 0.52f, 18f, 9f, 22f, 255, 168, 208, 0.25f),
            (0.88f, 0.28f, 13f, 6f, -18f, 255, 218, 236, 0.22f),
        ];
        foreach (var (px, py, rx, ry, angle, r, g, b, alpha) in petals)
        {
            canvas.Save();
            canvas.Translate(width * px, height * py);
            canvas.RotateDegrees(angle);
            using var paint = new SKPaint
            {
                Color = new SKColor(r, g, b, (byte)Math.Clamp(alpha * 255f, 0, 255)),
                IsAntialias = true,
                BlendMode = SKBlendMode.Plus,
                MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 6.5f * s),
            };
            canvas.DrawOval(new SKRect(-rx * s, -ry * s, rx * s, ry * s), paint);
            canvas.Restore();
        }

        DrawVignette(canvas, width, height, 108);
    }

    private static void DrawPrismStudio(SKCanvas canvas, int width, int height)
    {
        float s = Scale(width, height);

        // 纯中性暗石墨灰棚底（零色偏，用于客观光学验收）
        using (var bgPaint = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0),
                new SKPoint(0, height),
                [new SKColor(18, 20, 25), new SKColor(30, 33, 40), new SKColor(16, 18, 22)],
                [0f, 0.50f, 1f],
                SKShaderTileMode.Clamp),
        })
        {
            canvas.DrawRect(0, 0, width, height, bgPaint);
        }

        // 棚灯柔顶光（纯中性白）
        DrawRadialGlow(canvas, width * 0.50f, height * 0.44f, MathF.Max(width, height) * 0.48f,
            [new SKColor(232, 238, 248, 30), new SKColor(180, 188, 204, 10), SKColors.Transparent],
            [0f, 0.55f, 1f]);

        // 双级精密参考刻度网格（次格 + 主格）
        int major = Math.Max(40, (int)MathF.Round(width / 16f));
        int minor = Math.Max(20, major / 2);
        DrawGrid(canvas, width, height, minor, new SKColor(255, 255, 255, 10));
        DrawGrid(canvas, width, height, major, new SKColor(255, 255, 255, 24));

        // 棱镜色散光谱束（左上 -> 右下，覆盖完整冷暖色相）
        DrawNeonBeam(canvas, width * -0.02f, height * 0.04f, width * 1.02f, height * 0.62f,
            new SKColor(255, 82, 96), new SKColor(255, 224, 228), 6.2f * s, 0.78f);
        DrawNeonBeam(canvas, width * -0.02f, height * 0.11f, width * 1.02f, height * 0.70f,
            new SKColor(255, 198, 72), new SKColor(255, 244, 214), 6.2f * s, 0.78f);
        DrawNeonBeam(canvas, width * -0.02f, height * 0.18f, width * 1.02f, height * 0.78f,
            new SKColor(70, 236, 152), new SKColor(224, 255, 238), 6.2f * s, 0.76f);
        DrawNeonBeam(canvas, width * -0.02f, height * 0.25f, width * 1.02f, height * 0.86f,
            new SKColor(58, 206, 255), new SKColor(224, 248, 255), 6.2f * s, 0.78f);
        DrawNeonBeam(canvas, width * -0.02f, height * 0.32f, width * 1.02f, height * 0.94f,
            new SKColor(138, 114, 255), new SKColor(234, 228, 255), 6.2f * s, 0.76f);

        // 反向中性高反差纯白参考光束（右上 -> 左下）
        DrawNeonBeam(canvas, width * -0.02f, height * 0.86f, width * 1.02f, height * 0.14f,
            new SKColor(224, 234, 248), new SKColor(255, 255, 255), 8.5f * s, 0.82f);

        // 中性参考光环
        DrawBokehRing(canvas, width * 0.32f, height * 0.44f, 44f * s, 2.8f * s, new SKColor(234, 240, 248), 0.34f);
        DrawBokehRing(canvas, width * 0.52f, height * 0.50f, 32f * s, 2.6f * s, new SKColor(234, 240, 248), 0.38f);
        DrawBokehRing(canvas, width * 0.70f, height * 0.56f, 48f * s, 2.8f * s, new SKColor(234, 240, 248), 0.34f);

        // 四角取景器 L 形校准标线
        using (var markPaint = new SKPaint
        {
            Color = new SKColor(255, 255, 255, 58),
            StrokeWidth = MathF.Max(1.5f, 2f * s),
            Style = SKPaintStyle.Stroke,
            IsAntialias = true,
        })
        {
            float pad = 28f * s;
            float len = 26f * s;
            // 左上
            canvas.DrawLine(pad, pad + len, pad, pad, markPaint);
            canvas.DrawLine(pad, pad, pad + len, pad, markPaint);
            // 右上
            canvas.DrawLine(width - pad - len, pad, width - pad, pad, markPaint);
            canvas.DrawLine(width - pad, pad, width - pad, pad + len, markPaint);
            // 左下
            canvas.DrawLine(pad, height - pad - len, pad, height - pad, markPaint);
            canvas.DrawLine(pad, height - pad, pad + len, height - pad, markPaint);
            // 右下
            canvas.DrawLine(width - pad - len, height - pad, width - pad, height - pad, markPaint);
            canvas.DrawLine(width - pad, height - pad, width - pad, height - pad - len, markPaint);
        }

        DrawVignette(canvas, width, height, 92);
    }

    private static void DrawDaylightPaper(SKCanvas canvas, int width, int height)
    {
        float s = Scale(width, height);

        // 暖象牙白至晴空浅蓝晨光纸感底
        using (var bgPaint = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0),
                new SKPoint(width, height),
                [new SKColor(246, 242, 234), new SKColor(238, 243, 249), new SKColor(227, 236, 246)],
                [0f, 0.54f, 1f],
                SKShaderTileMode.Clamp),
        })
        {
            canvas.DrawRect(0, 0, width, height, bgPaint);
        }

        // 左上暖晨曦金光晕 + 右下淡晴空蓝晕
        DrawRadialGlow(canvas, width * 0.22f, height * 0.24f, MathF.Max(width, height) * 0.50f,
            [new SKColor(255, 214, 158, 96), new SKColor(255, 232, 198, 36), SKColors.Transparent],
            [0f, 0.55f, 1f], SKBlendMode.SrcOver);
        DrawRadialGlow(canvas, width * 0.78f, height * 0.72f, MathF.Max(width, height) * 0.48f,
            [new SKColor(156, 210, 255, 86), new SKColor(198, 212, 255, 34), SKColors.Transparent],
            [0f, 0.55f, 1f], SKBlendMode.SrcOver);

        // 淡淡的坐标纸参考网格
        DrawGrid(canvas, width, height, Math.Max(36, (int)MathF.Round(width / 18f)), new SKColor(72, 98, 128, 22));

        // 浅色背景上的淡雅水彩/折光斜带（用 SrcOver 柔和叠色，不刺眼、不抢深色文字）
        DrawDaylightRibbon(canvas, width * -0.02f, height * 0.16f, width * 1.02f, height * 0.74f,
            new SKColor(246, 174, 118), 16f * s, 0.30f);
        DrawDaylightRibbon(canvas, width * -0.02f, height * 0.78f, width * 1.02f, height * 0.20f,
            new SKColor(96, 184, 245), 16f * s, 0.28f);
        DrawDaylightRibbon(canvas, width * 0.06f, height * 1.04f, width * 1.04f, height * -0.04f,
            new SKColor(166, 146, 236), 12f * s, 0.22f);

        // 柔和半透明白/淡金散景环
        DrawDaylightRing(canvas, width * 0.28f, height * 0.40f, 44f * s, 3.2f * s, new SKColor(255, 255, 255, 160));
        DrawDaylightRing(canvas, width * 0.52f, height * 0.56f, 52f * s, 3.4f * s, new SKColor(112, 186, 240, 88));
        DrawDaylightRing(canvas, width * 0.72f, height * 0.36f, 36f * s, 3.0f * s, new SKColor(242, 178, 126, 92));

        // 极轻微纸边暖灰椭圆暗角，增强边界层次
        DrawEllipticalVignette(canvas, width, height, new SKColor(136, 152, 176, 14), new SKColor(124, 142, 168, 34));
    }

    private static void DrawRadialGlow(
        SKCanvas canvas,
        float cx,
        float cy,
        float radius,
        SKColor[] colors,
        float[] stops,
        SKBlendMode blendMode = SKBlendMode.SrcOver)
    {
        using var paint = new SKPaint
        {
            Shader = SKShader.CreateRadialGradient(new SKPoint(cx, cy), MathF.Max(1f, radius), colors, stops, SKShaderTileMode.Clamp),
            BlendMode = blendMode,
            IsAntialias = true,
        };
        canvas.DrawRect(0, 0, canvas.DeviceClipBounds.Width, canvas.DeviceClipBounds.Height, paint);
    }

    private static void DrawGrid(SKCanvas canvas, int width, int height, int step, SKColor color)
    {
        using var gridPaint = new SKPaint
        {
            Color = color,
            StrokeWidth = 1f,
            IsAntialias = false,
        };
        for (int x = step; x < width; x += step)
            canvas.DrawLine(x, 0, x, height, gridPaint);
        for (int y = step; y < height; y += step)
            canvas.DrawLine(0, y, width, y, gridPaint);
    }

    private static void DrawNeonBeam(
        SKCanvas canvas,
        float x1,
        float y1,
        float x2,
        float y2,
        SKColor glowColor,
        SKColor coreColor,
        float baseWidth,
        float intensity)
    {
        ReadOnlySpan<(float WidthMul, float BlurMul, SKColor Color, float Alpha)> layers =
        [
            (3.8f, 2.4f, glowColor, 0.26f * intensity),
            (2.0f, 1.15f, glowColor, 0.54f * intensity),
            (0.95f, 0.42f, coreColor, 0.76f * intensity),
            (0.36f, 0.12f, SKColors.White, 0.64f * intensity),
        ];

        foreach (var (wMul, bMul, color, alpha) in layers)
        {
            float blurSigma = MathF.Max(0.5f, baseWidth * bMul);
            using var paint = new SKPaint
            {
                Color = color.WithAlpha((byte)Math.Clamp(alpha * 255f, 0, 255)),
                StrokeWidth = MathF.Max(1f, baseWidth * wMul),
                StrokeCap = SKStrokeCap.Round,
                Style = SKPaintStyle.Stroke,
                IsAntialias = true,
                BlendMode = SKBlendMode.Plus,
                MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blurSigma),
            };
            canvas.DrawLine(x1, y1, x2, y2, paint);
        }
    }

    private static void DrawAuroraRibbon(
        SKCanvas canvas,
        int width,
        int height,
        float scale,
        SKPoint p0,
        SKPoint c1,
        SKPoint c2,
        SKPoint p1,
        SKColor startColor,
        SKColor endColor,
        float baseWidth,
        float intensity)
    {
        using var path = new SKPath();
        path.MoveTo(p0.X * width, p0.Y * height);
        path.CubicTo(c1.X * width, c1.Y * height, c2.X * width, c2.Y * height, p1.X * width, p1.Y * height);

        ReadOnlySpan<(float WidthMul, float BlurMul, float Alpha)> layers =
        [
            (3.2f, 1.55f, 0.24f * intensity),
            (1.65f, 0.72f, 0.44f * intensity),
            (0.68f, 0.28f, 0.56f * intensity),
        ];

        foreach (var (wMul, bMul, alpha) in layers)
        {
            byte a = (byte)Math.Clamp(alpha * 255f, 0, 255);
            using var paint = new SKPaint
            {
                Shader = SKShader.CreateLinearGradient(
                    new SKPoint(0, 0),
                    new SKPoint(width, height),
                    [startColor.WithAlpha(a), endColor.WithAlpha(a)],
                    [0f, 1f],
                    SKShaderTileMode.Clamp),
                StrokeWidth = MathF.Max(1.5f, baseWidth * wMul),
                StrokeCap = SKStrokeCap.Round,
                Style = SKPaintStyle.Stroke,
                IsAntialias = true,
                BlendMode = SKBlendMode.Plus,
                MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, MathF.Max(1f, baseWidth * bMul + 2f * scale)),
            };
            canvas.DrawPath(path, paint);
        }
    }

    private static void DrawBokehRing(
        SKCanvas canvas,
        float cx,
        float cy,
        float radius,
        float strokeWidth,
        SKColor color,
        float intensity)
    {
        // 内填充柔辉
        DrawSoftOrb(canvas, cx, cy, radius * 1.05f, color, intensity * 0.24f);

        // 外柔光环
        using (var outer = new SKPaint
        {
            Color = color.WithAlpha((byte)Math.Clamp(intensity * 0.75f * 255f, 0, 255)),
            StrokeWidth = MathF.Max(1.5f, strokeWidth * 2.2f),
            Style = SKPaintStyle.Stroke,
            IsAntialias = true,
            BlendMode = SKBlendMode.Plus,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, MathF.Max(1f, strokeWidth * 1.9f)),
        })
        {
            canvas.DrawCircle(cx, cy, radius, outer);
        }

        // 细亮环边缘
        using (var ring = new SKPaint
        {
            Color = color.WithAlpha((byte)Math.Clamp(intensity * 0.92f * 255f, 0, 255)),
            StrokeWidth = MathF.Max(1f, strokeWidth * 0.85f),
            Style = SKPaintStyle.Stroke,
            IsAntialias = true,
            BlendMode = SKBlendMode.Plus,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, MathF.Max(0.5f, strokeWidth * 0.45f)),
        })
        {
            canvas.DrawCircle(cx, cy, radius, ring);
        }
    }

    private static void DrawSoftOrb(SKCanvas canvas, float cx, float cy, float radius, SKColor color, float intensity)
    {
        byte aCore = (byte)Math.Clamp(intensity * 255f, 0, 255);
        byte aMid = (byte)Math.Clamp(intensity * 0.42f * 255f, 0, 255);
        using var paint = new SKPaint
        {
            Shader = SKShader.CreateRadialGradient(
                new SKPoint(cx, cy),
                MathF.Max(1f, radius),
                [color.WithAlpha(aCore), color.WithAlpha(aMid), SKColors.Transparent],
                [0f, 0.55f, 1f],
                SKShaderTileMode.Clamp),
            BlendMode = SKBlendMode.Plus,
            IsAntialias = true,
        };
        canvas.DrawCircle(cx, cy, radius, paint);
    }

    private static void DrawDaylightRibbon(
        SKCanvas canvas,
        float x1,
        float y1,
        float x2,
        float y2,
        SKColor color,
        float baseWidth,
        float intensity)
    {
        using (var outer = new SKPaint
        {
            Color = color.WithAlpha((byte)Math.Clamp(intensity * 0.55f * 255f, 0, 255)),
            StrokeWidth = MathF.Max(2f, baseWidth * 2.8f),
            StrokeCap = SKStrokeCap.Round,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, MathF.Max(2f, baseWidth * 1.4f)),
        })
        {
            canvas.DrawLine(x1, y1, x2, y2, outer);
        }

        using (var inner = new SKPaint
        {
            Color = color.WithAlpha((byte)Math.Clamp(intensity * 0.95f * 255f, 0, 255)),
            StrokeWidth = MathF.Max(1f, baseWidth * 0.72f),
            StrokeCap = SKStrokeCap.Round,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, MathF.Max(0.8f, baseWidth * 0.35f)),
        })
        {
            canvas.DrawLine(x1, y1, x2, y2, inner);
        }
    }

    private static void DrawDaylightRing(SKCanvas canvas, float cx, float cy, float radius, float strokeWidth, SKColor color)
    {
        using var paint = new SKPaint
        {
            Color = color,
            StrokeWidth = MathF.Max(1f, strokeWidth),
            Style = SKPaintStyle.Stroke,
            IsAntialias = true,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, MathF.Max(0.8f, strokeWidth * 0.75f)),
        };
        canvas.DrawCircle(cx, cy, radius, paint);
    }

    private static void DrawVignette(SKCanvas canvas, int width, int height, byte edgeAlpha)
        => DrawEllipticalVignette(
            canvas,
            width,
            height,
            new SKColor(4, 6, 14, (byte)(edgeAlpha * 0.42f)),
            new SKColor(2, 4, 10, edgeAlpha));

    private static void DrawEllipticalVignette(SKCanvas canvas, int width, int height, SKColor midColor, SKColor edgeColor)
    {
        canvas.Save();
        canvas.Translate(width * 0.5f, height * 0.5f);
        canvas.Scale(width * 0.68f, height * 0.68f);
        using var paint = new SKPaint
        {
            Shader = SKShader.CreateRadialGradient(
                SKPoint.Empty,
                1.08f,
                [SKColors.Transparent, midColor, edgeColor],
                [0.48f, 0.80f, 1.0f],
                SKShaderTileMode.Clamp),
            BlendMode = SKBlendMode.SrcOver,
            IsAntialias = true,
        };
        canvas.DrawRect(-1.2f, -1.2f, 2.4f, 2.4f, paint);
        canvas.Restore();
    }
}
