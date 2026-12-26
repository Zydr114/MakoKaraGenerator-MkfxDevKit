using System;
using System.Collections.Immutable;
using MakoKaraGenerator.Scripting;
using MakoKaraGenerator.Scripting.V2;

public sealed record RadioPlan(Signal<float> Bass, double Gain, double Height, double Gap) : PreparedEffect;

public sealed class Radio : IPureVisualEffect<RadioPlan>
{
    public RadioPlan Declare(DeclareContext source)
    {
        var p = source.Parameters;
        return new RadioPlan(source.Audio.Mix.Band(35, 168).AttackRelease(18, p.GetNumber("release")),
            p.GetNumber("gain"), p.GetNumber("height"), p.GetNumber("gap"))
        {
            VisualOutputs = [new(new("meter"), VisualPrimitiveKind.Segments, OverlayLayer.BehindText)]
        };
    }

    public void Evaluate(in TextFrame frame, RadioPlan plan, TextOutput output)
    {
        foreach (var token in frame.Geometry)
        {
            output.SetFill(token.WithRuby, TextState.Unsung, MaterialValue.Solid(new ColorRgba(.60, .90, 1, 1)));
            output.SetFill(token.WithRuby, TextState.Sung, MaterialValue.Solid(new ColorRgba(1, .72, .36, 1)));
        }
    }

    public void EvaluateVisuals(in VisualFrame frame, RadioPlan plan, VisualOutput output)
    {
        var bins = frame.Audio.Mix.Spectrum(frame.TimeUs).Bins;
        double bass = Math.Sqrt(Math.Clamp((plan.Bass.Sample(frame.TimeUs) ?? 0) * plan.Gain, 0, 1));
        var strokes = ImmutableArray.CreateBuilder<Segment>();
        foreach (var line in frame.FinalGeometry.Lines)
        {
            var g = line.BaseGeometry;
            if (g.IsClipped || g.InkBounds is not { } box || box.Width < 2 || box.Height < 2) continue;
            var span = frame.Content.GetLine(line.Target.LineId).TimeRange;
            if (span is not TimeRange t || frame.TimeUs < t.StartUs || frame.TimeUs >= t.EndUs) continue;
            double progress = (frame.TimeUs - t.StartUs) / (double)(t.EndUs - t.StartUs);
            double unit = Math.Min(box.Height, box.Width * .45);
            double y = box.Bottom + unit * plan.Gap;
            int half = (int)Math.Clamp(6 * box.Width / unit, 8, 48);
            double step = box.Width / (2 * half);
            double pen = Math.Max(1, step * .65);
            // Mirror a bank of logarithmic peak detectors around the center.
            for (int i = 0; i < half; ++i)
            {
                double u = (i + .5) / half;
                int from = (int)Math.Pow(640, (double)i / half);
                int end = Math.Max(from + 1, (int)Math.Pow(640, (i + 1.0) / half));
                double peak = 0;
                for (int k = from; k < end && k < bins.Length; ++k)
                    peak = Math.Max(peak, bins[k]);
                double v = Math.Sqrt(Math.Clamp(peak * plan.Gain * (1 + 2 * u), 0, 1));
                double envelope = bass * (.22 + .12 * Math.Cos(15 * u)) * (1 - u);
                double height = unit * plan.Height * Math.Min(1, .055 + .75 * v + envelope);
                for (int side = -1; side <= 1; side += 2)
                {
                    double x = box.Center.X + side * step * (i + .5);
                    double mix = .5 + side * u * .5;
                    double r = .20 + .8 * Math.Min(1, mix * 1.6);
                    double b = .28 + .72 * Math.Min(1, 1.65 * (1 - mix));
                    var color = new ColorRgba(r, .88 - .55 * Math.Sin(Math.PI * mix), b, .92);
                    strokes.Add(new(g.MapPoint(new(x, y)), g.MapPoint(new(x, y + height)), pen, color));
                    if (v > .06)
                        strokes.Add(new(g.MapPoint(new(x, y + height + pen * .45)),
                            g.MapPoint(new(x, y + height + pen * .80)), pen, new(1, .94, .79, .95)));
                }
            }
            double needle = box.Left + box.Width * progress;
            strokes.Add(new(g.MapPoint(new(box.Left, y - .055 * unit)), g.MapPoint(new(box.Right, y - .055 * unit)),
                unit * .011, new(.6, .8, 1, .42)));
            strokes.Add(new(g.MapPoint(new(needle, y - unit * .115)), g.MapPoint(new(needle, y + unit * .09)),
                unit * .031, new(1, 1, .90, 1)));
            if (strokes.Count >= 600) break;
        }
        if (strokes.Count > 0) output.DrawSegments(new("meter"), strokes.ToImmutable(), OverlayLayer.BehindText);
    }
}
