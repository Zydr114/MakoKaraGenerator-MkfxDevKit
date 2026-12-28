using SkiaSharp;

namespace MakoKaraGenerator.MkfxCli.Runtime;

internal static class BackgroundPresetRenderer
{
    internal const string Default = "midnight-silk";
    internal sealed record BackgroundPresetInfo(string Name, string Description, string RecommendedFor);
    internal static readonly BackgroundPresetInfo[] Presets =
    [
        new(Default, "深蓝绸缎与靛紫细褶", "默认，浅色字、粒子与辉光"),
        new("tide", "青墨水纹与细金波线", "透明、扭曲与水波"),
        new("ember", "棕红铜箔与琥珀拉丝", "暖色、金属与火焰"),
        new("halftone", "莓紫双色网点印刷", "流行、跳动与描边"),
        new("washi", "象牙和纸、朱日与金箔", "亮底、水墨与深色字"),
        new("optics", "冷暖色带与标尺网格", "折射、模糊、采样与边缘对照"),
    ];
    internal static string Help => string.Join(Environment.NewLine, Presets.Select(p =>
        $"  {p.Name,-15} {p.Description}（{p.RecommendedFor}）")) + "\n  solid           纯深色，也可指定本地图片";

    internal static bool TryNormalizePresetName(string raw, out string canonicalName)
    {
        canonicalName = raw.Trim().ToLowerInvariant() switch
        {
            "dark-stage" => Default,
            "aurora-stage" => "tide",
            "sunset-stage" => "ember",
            "sakura-stage" => "halftone",
            "daylight-paper" => "washi",
            "prism-studio" or "checkerboard" or "neon-stage" or "material-stage" => "optics",
            var name => name,
        };
        foreach (var preset in Presets)
            if (preset.Name == canonicalName) return true;
        canonicalName = "";
        return false;
    }

    internal static string Canonical(string spec) => TryNormalizePresetName(spec, out var name) ? name : spec;

    internal static string EnsurePresetPath(string canonicalName, int width, int height)
    {
        string dir = Path.Combine(EmbeddedResources.GetUserCacheRoot(), "assets");
        Directory.CreateDirectory(dir);
        string target = Path.Combine(dir, $"{canonicalName}-{width}x{height}-v2.png");
        if (File.Exists(target)) return target;

        using var bitmap = RenderBitmap(canonicalName, width, height);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, png.ToArray());
            File.Move(temp, target, overwrite: true);
        }
        finally { File.Delete(temp); }
        return target;
    }

    // 材质以画面比例采样。将高频细节与高亮集中在两端，歌词区域保留低对比度的纹理。
    internal static SKBitmap RenderBitmap(string name, int width, int height)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        var pixels = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, SKColor>(bitmap.GetPixelSpan());
        var random = new Random(210);
        for (int y = 0; y < height; y++)
        {
            float v = (y + .5f) / height;
            float grain = random.NextSingle() - .5f;
            for (int x = 0; x < width; x++)
            {
                float u = (x + .5f) / width;
                float edge = (v - .5f) * (v - .5f) * 4;
                float noise = (random.NextSingle() - .5f) * 5;
                float r, g, b;
                switch (name)
                {
                    case Default:
                        float f = u + .42f * v + .135f * MathF.Sin(v * 4 + u * 3) + .04f * MathF.Sin(u * 8 - v * 5);
                        float silk = (.45f + .27f * MathF.Cos(f * 15) + .20f * MathF.Cos(f * 26) + .08f * MathF.Cos(f * 56)) * (.45f + edge);
                        r = 10 + (12 + u * 50) * silk;
                        g = 15 + (49 - u * 30) * silk;
                        b = 32 + 85 * silk;
                        break;
                    case "tide":
                        float wave = Waves(u, v);
                        float teal = (.45f + .35f * MathF.Cos(wave * 18) + .2f * MathF.Sin(wave * 45)) * (.45f + edge);
                        r = 6 + 12 * teal; g = 32 + 90 * teal; b = 42 + 84 * teal;
                        break;
                    case "ember":
                        float copper = (.5f + .32f * MathF.Sin(9 * u + v * 7) + .18f * MathF.Sin(20 * u + 6 * v)) * (.55f + edge);
                        noise += grain * (4 + copper * 12);
                        r = 47 + 120 * copper; g = 16 + 63 * copper; b = 22 + 15 * copper;
                        break;
                    case "halftone":
                        float ink = .5f + .5f * MathF.Sin(4 * u - 3 * v + 2);
                        r = 40 + (42 + 66 * edge) * ink; g = 18 + 15 * edge; b = 70 + 42 * (1 - ink);
                        break;
                    case "washi":
                        noise *= 2.6f;
                        r = 245 - 15 * v; g = 239 - 21 * v; b = 220 - 27 * v;
                        break;
                    case "optics":
                        float stripe = (u * 8 + v * 2) % 1;
                        float light = .6f + .45f * edge;
                        r = (stripe < .33f ? 135 : 28) * light;
                        g = (stripe < .33f ? 65 : stripe < .67f ? 110 : 42) * light;
                        b = (stripe < .33f ? 47 : stripe < .67f ? 116 : 79) * light;
                        break;
                    default: throw new ArgumentException($"未知纹理 {name}");
                }
                pixels[y * width + x] = new(Channel(r + noise), Channel(g + noise), Channel(b + noise));
            }
        }
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint { IsAntialias = true };
        float scale = Math.Min(width / 1280f, height / 720f);
        if (name == "tide")
        {
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = Math.Max(.65f, scale);
            for (int i = 0; i < 40; i++)
            {
                float h = i < 20 ? (i - 5) * .012f : 1 - (i - 25) * .012f;
                paint.Color = i % 8 == 0 ? new(255, 213, 131, 122) : new(126, 230, 202, 70);
                using var path = new SKPath();
                for (int j = 0; j <= 320; j++)
                {
                    float u = j / 320f;
                    var point = new SKPoint(u * width, (2 * h - Waves(u, h)) * height);
                    if (j == 0) path.MoveTo(point); else path.LineTo(point);
                }
                canvas.DrawPath(path, paint);
            }
        }
        if (name is "halftone" or "optics")
        {
            float step = Math.Max(4, scale * (name == "optics" ? 40 : 10));
            for (float y = 0; y < height; y += step)
            {
                paint.Color = new(203, 242, 255, 80);
                if (name == "optics") canvas.DrawLine(0, y, width, y, paint);
                else
                    for (float x = 0; x < width; x += step)
                    {
                        float d = MathF.Abs(y / height - .5f + .1f * MathF.Sin(7 * x / width));
                        paint.Color = new(255, 157, 181, 81);
                        canvas.DrawCircle(x, y, step * (.04f + 1.1f * d * d), paint);
                    }
            }
            if (name == "optics")
                for (float x = 0; x < width; x += step) canvas.DrawLine(x, 0, x, height, paint);
        }
        if (name == "washi")
        {
            paint.Color = new(200, 68, 41, 171);
            canvas.DrawCircle(.84f * width, .16f * height, scale * 89, paint);
            for (int i = 0; i < 5400; i++)
            {
                float x = random.NextSingle() * width, y = random.NextSingle() * height;
                paint.Color = new(106, 66, 30, 25);
                canvas.DrawLine(x, y, x + random.NextSingle() * 13 * scale, y + (random.NextSingle() - .5f) * 12 * scale, paint);
                if (i % 5 == 0 && (y < height * .14f || y > height * .85f))
                {
                    paint.Color = new(178, 125, 38, 146);
                    canvas.DrawRect(x, y, random.NextSingle() * 9 * scale, random.NextSingle() * 5 * scale, paint);
                }
            }
        }
        return bitmap;

        static byte Channel(float n) => (byte)Math.Clamp(n, 0, 255);
        static float Waves(float u, float v) => v + .10f * MathF.Sin(6 * u + v * 4) + .045f * MathF.Sin(13 * u - v * 3);
    }
}
