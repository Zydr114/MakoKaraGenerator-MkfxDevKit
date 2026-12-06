using System.Globalization;
using MakoKaraGenerator.MkfxCli.Runtime;
using SkiaSharp;

namespace MakoKaraGenerator.MkfxCli.Verification;

internal sealed record ContactSheetFrame(RenderedFrameData Frame, long ChangedPixels);

internal static class ContactSheetRenderer
{
    /// <summary>
    /// 将一个变体的 normal（上行）与 transparent（下行，叠加深色棋盘格底纹）采样帧拼为单张验收拼图，
    /// 便于人类一眼检查与 Agent 单次读图自检全生命周期。
    /// </summary>
    internal static void WriteContactSheet(
        string outputPath,
        string title,
        string subtitle,
        IReadOnlyList<ContactSheetFrame> normalFrames,
        IReadOnlyList<ContactSheetFrame> transparentFrames)
    {
        int cols = Math.Max(1, Math.Max(normalFrames.Count, transparentFrames.Count));
        int srcW = normalFrames.Count > 0 ? normalFrames[0].Frame.Width : (transparentFrames.Count > 0 ? transparentFrames[0].Frame.Width : 1280);
        int srcH = normalFrames.Count > 0 ? normalFrames[0].Frame.Height : (transparentFrames.Count > 0 ? transparentFrames[0].Frame.Height : 720);

        int cellW = Math.Clamp(1920 / cols, 320, 480);
        int cellH = (int)Math.Round(cellW * (srcH / (double)srcW));
        const int pad = 12;
        const int headerH = 56;
        const int labelH = 26;

        int rows = (normalFrames.Count > 0 ? 1 : 0) + (transparentFrames.Count > 0 ? 1 : 0);
        int totalW = pad + cols * (cellW + pad);
        int totalH = headerH + pad + rows * (cellH + labelH + pad);

        using var surface = SKSurface.Create(new SKImageInfo(totalW, totalH, SKColorType.Bgra8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(new SKColor(18, 21, 28));

        using var typeface = LoadLabelTypeface();
        using var titleFont = new SKFont(typeface, 20f);
        using var subFont = new SKFont(typeface, 13f);
        using var badgeFont = new SKFont(typeface, 13f);
        using var textPaint = new SKPaint { Color = new SKColor(238, 242, 248), IsAntialias = true };
        using var subPaint = new SKPaint { Color = new SKColor(156, 168, 188), IsAntialias = true };
        using var borderPaint = new SKPaint { Color = new SKColor(60, 68, 84), Style = SKPaintStyle.Stroke, StrokeWidth = 1f };

        canvas.DrawText(title, pad, 26, SKTextAlign.Left, titleFont, textPaint);
        canvas.DrawText(subtitle, pad, 46, SKTextAlign.Left, subFont, subPaint);

        int rowIndex = 0;
        if (normalFrames.Count > 0)
        {
            DrawRow(canvas, normalFrames, "NORMAL", drawChecker: false, rowIndex++, cellW, cellH, pad, headerH, labelH, badgeFont, textPaint, borderPaint);
        }
        if (transparentFrames.Count > 0)
        {
            DrawRow(canvas, transparentFrames, "TRANSPARENT", drawChecker: true, rowIndex, cellW, cellH, pad, headerH, labelH, badgeFont, textPaint, borderPaint);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(outputPath, data.ToArray());
    }

    private static void DrawRow(
        SKCanvas canvas,
        IReadOnlyList<ContactSheetFrame> frames,
        string modeLabel,
        bool drawChecker,
        int rowIndex,
        int cellW,
        int cellH,
        int pad,
        int headerH,
        int labelH,
        SKFont badgeFont,
        SKPaint textPaint,
        SKPaint borderPaint)
    {
        int top = headerH + pad + rowIndex * (cellH + labelH + pad);
        using var labelBg = new SKPaint { Color = new SKColor(28, 33, 44) };
        using var errPaint = new SKPaint { Color = new SKColor(255, 110, 110), IsAntialias = true };

        for (int col = 0; col < frames.Count; col++)
        {
            int left = pad + col * (cellW + pad);
            var item = frames[col];
            var imgRect = new SKRect(left, top, left + cellW, top + cellH);

            if (drawChecker)
                DrawAlphaCheckerboard(canvas, imgRect, tileSize: 12);

            using var bmp = FixtureFactory.ToBitmap(item.Frame.Width, item.Frame.Height, item.Frame.Pixels);
            using var img = SKImage.FromBitmap(bmp);
            canvas.DrawImage(img, imgRect, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            canvas.DrawRect(imgRect, borderPaint);

            var capRect = new SKRect(left, top + cellH, left + cellW, top + cellH + labelH);
            canvas.DrawRect(capRect, labelBg);
            canvas.DrawRect(capRect, borderPaint);

            string caption = string.Create(CultureInfo.InvariantCulture,
                $"{modeLabel}  {item.Frame.TimeUs / 1e6:F2}s   Δ{item.ChangedPixels:N0}px{(item.Frame.HasError ? " [ERR]" : "")}");
            canvas.DrawText(caption, left + 8, top + cellH + 17, SKTextAlign.Left, badgeFont, item.Frame.HasError ? errPaint : textPaint);
        }
    }

    private static void DrawAlphaCheckerboard(SKCanvas canvas, SKRect rect, int tileSize)
    {
        using var light = new SKPaint { Color = new SKColor(46, 51, 62) };
        using var dark = new SKPaint { Color = new SKColor(30, 34, 42) };
        canvas.Save();
        canvas.ClipRect(rect);
        for (float y = rect.Top; y < rect.Bottom; y += tileSize)
        {
            int iy = (int)((y - rect.Top) / tileSize);
            for (float x = rect.Left; x < rect.Right; x += tileSize)
            {
                int ix = (int)((x - rect.Left) / tileSize);
                canvas.DrawRect(x, y, tileSize, tileSize, ((ix + iy) & 1) == 0 ? light : dark);
            }
        }
        canvas.Restore();
    }

    private static SKTypeface LoadLabelTypeface()
    {
        try
        {
            using var data = SKData.CreateCopy(EmbeddedResources.GetEmbeddedFontBytes().Span);
            return SKTypeface.FromData(data, 0) ?? SKTypeface.Default;
        }
        catch
        {
            return SKTypeface.Default;
        }
    }
}
