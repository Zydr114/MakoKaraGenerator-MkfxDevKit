using System;
using System.Collections.Immutable;
using MakoKaraGenerator.Scripting;
using MakoKaraGenerator.Scripting.V2;

public sealed record FanPlan(double OpenUs, double Arch, double Lift, double Ornament, bool Clean) : PreparedEffect;

public sealed class Fan : IPureVisualEffect<FanPlan>
{
    public FanPlan Declare(DeclareContext source)
    {
        var p = source.Parameters;
        return new FanPlan(1000 * p.GetNumber("openMs"), p.GetNumber("arch"),
            p.GetNumber("lift"), p.GetNumber("ornament"), p.GetBoolean("clean"))
        {
            VisualOutputs = [new(new("ribs"), VisualPrimitiveKind.Segments, OverlayLayer.BehindText),
                new(new("beads"), VisualPrimitiveKind.Dots, OverlayLayer.BehindText)]
        };
    }

    public void Evaluate(in TextFrame frame, FanPlan plan, TextOutput output)
    {
        foreach (var group in frame.GroupGeometry)
            output.SetCamera(group.Target, Camera25D.Perspective(1.05, 8, 18000));
        foreach (var load in frame.LineLoads)
        {
            double lo = double.MaxValue, hi = double.MinValue;
            foreach (var g in frame.Geometry)
            {
                if (g.WithRuby.BindingId != load.Line.BindingId) continue;
                var b = g.BaseGeometry.AdvanceBounds;
                lo = Math.Min(lo, b.Left);
                hi = Math.Max(hi, b.Right);
            }
            if (hi <= lo) continue;
            foreach (var g in frame.Geometry)
            {
                var target = g.WithRuby;
                if (target.BindingId != load.Line.BindingId || !g.FamilyGeometry.CanTransformIndependently) continue;
                var box = g.BaseGeometry.AdvanceBounds;
                double h = Math.Max(1, box.Height);
                double offset = box.Center.X - (lo + hi) * .5;
                double u = offset * 2 / (hi - lo);
                double age = (frame.TimeUs - load.RevealTimeUs) / plan.OpenUs;
                double progress = Math.Clamp((age - Math.Abs(u) * .35) / .65, 0, 1);
                double fold = (1 - progress) * (1 - progress);
                double pop = 0;
                foreach (var t in frame.Presentations.TokensInBinding)
                    if (t.WithRuby == target && t.Performance.IsCurrent && t.Performance.Progress is double p)
                        pop = Math.Sin(Math.PI * p);
                double lift = plan.Lift * pop;
                double angle = u * (.46 * plan.Arch + .4 * fold);
                double yaw = (offset < 0 ? -1 : 1) * (1.25 * fold + .34 * pop);
                var hinge = Transform3D.RotateZ(angle).Compose(Transform3D.RotateY(yaw))
                    .Compose(Transform3D.RotateX(-.52 * fold + .23 * pop));
                var pose = Transform3D.Around(box.Center, hinge);
                var slide = Transform3D.Translate(offset * (.045 * plan.Arch - .92 * fold),
                    h * (.72 * fold + (.64 * u * u - .22) * plan.Arch - lift),
                    h * (-.36 * fold + .16 * pop));
                output.AppendTransform3D(target, slide.Compose(pose));
                output.MultiplyOpacity(target, Math.Min(1, progress * 3));
                if (plan.Clean)
                {
                    output.SetStrokes(target, TextState.Both, Array.Empty<StrokeValue>());
                    output.SetShadow(target, TextState.Both, null);
                }
                output.SetFill(target, TextState.Unsung, MaterialValue.Solid(new ColorRgba(.075, .20, .25, 1)));
                output.SetFill(target, TextState.Sung, MaterialValue.Solid(new ColorRgba(.84, .17, .095, 1)));
            }
        }
    }

    public void EvaluateVisuals(in VisualFrame frame, FanPlan plan, VisualOutput output)
    {
        if (plan.Ornament == 0) return;
        var ribs = ImmutableArray.CreateBuilder<Segment>();
        var beads = ImmutableArray.CreateBuilder<Dot>();
        foreach (var item in frame.FinalGeometry.Tokens)
        {
            var g = item.BaseGeometry;
            if (g.IsClipped || g.InkBounds is not { } ink || !g.CanTransformIndependently) continue;
            var load = frame.Indexes.Presentations.Get(item.WithRuby.BindingId);
            if (load is null || !load.Contains(frame.TimeUs)) continue;
            double age = (frame.TimeUs - load.RevealTimeUs) / plan.OpenUs;
            double opacity = plan.Ornament * Math.Clamp((age - .44) / .35, 0, 1);
            if (opacity == 0) continue;
            var b = g.AdvanceBounds;
            double h = Math.Max(1, b.Height);
            double x = b.Center.X;
            double y = Math.Max(ink.Bottom, g.Baseline.Y + .08 * h) + .11 * h;
            double r = Math.Min(.16 * h, b.Width * .35);
            if (r <= .01) continue;
            var top = g.MapPoint(new(x, y));
            var end = g.MapPoint(new(x, y + .13 * h));
            var gold = new ColorRgba(.77, .49, .16, opacity);
            ribs.Add(new(g.MapPoint(new(x - r, y)), g.MapPoint(new(x + r, y)), .012 * h, gold));
            ribs.Add(new(top, end, .009 * h, gold));
            beads.Add(new(end, .029 * h, gold));
            beads.Add(new(end, .018 * h, new(.78, .08, .045, opacity)));
            if (ribs.Count >= 240) break;
        }
        if (ribs.Count == 0) return;
        output.DrawSegments(new("ribs"), ribs.ToImmutable(), OverlayLayer.BehindText);
        output.DrawDots(new("beads"), beads.ToImmutable(), OverlayLayer.BehindText);
    }
}
