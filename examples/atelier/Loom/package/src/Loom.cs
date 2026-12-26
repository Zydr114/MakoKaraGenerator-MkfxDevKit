using System;
using System.Collections.Immutable;
using MakoKaraGenerator.Scripting;
using MakoKaraGenerator.Scripting.V2;

public sealed record LoomPlan(double WeaveUs, int Strips, double Reach, double Curl) : PreparedEffect;

public sealed class Loom : IPureVisualEffect<LoomPlan>
{
    public LoomPlan Declare(DeclareContext source)
    {
        var p = source.Parameters;
        return new(1000 * p.GetNumber("weave"), (int)Math.Round(p.GetNumber("strips")),
            p.GetNumber("reach"), p.GetNumber("curl"));
    }

    public void Evaluate(in TextFrame frame, LoomPlan plan, TextOutput output)
    {
        foreach (var load in frame.LineLoads)
            if (load.HideTimeUs is not null || frame.TimeUs - load.RevealTimeUs < plan.WeaveUs)
                output.RequestReplacement(load.Target);
    }

    static double Smooth(double x)
    {
        x = Math.Clamp(x, 0, 1);
        return x * x * (3 - 2 * x);
    }

    public void EvaluateVisuals(in VisualFrame frame, LoomPlan plan, VisualOutput output)
    {
        foreach (var target in frame.Replacements.GrantedTargets)
        {
            var binding = target switch
            {
                TextTarget.Line line => line.Value.BindingId,
                TextTarget.Family family => family.Value.BindingId,
                TextTarget.Base basic => basic.Value.BindingId,
                TextTarget.Cluster cluster => cluster.Value.BindingId,
                _ => default
            };
            var load = frame.Indexes.Presentations.Get(binding);
            double entry = load is null ? 1 : (frame.TimeUs - load.RevealTimeUs) / plan.WeaveUs;
            double exit = load?.HideTimeUs is long hide ? Math.Max(0, (frame.TimeUs - hide) / 520000d) : 0;
            var surface = frame.TextSurfaces.Get(target, TextSurfaceParts.All);
            var b = surface.Bounds;
            if (b.Width <= 0 || b.Height <= 0) b = new Rect2(0, 0, 1, 1);
            int n = plan.Strips;
            var moves = ImmutableArray.CreateBuilder<Affine2>(n);
            var fades = ImmutableArray.CreateBuilder<double>(n);
            for (int i = 0; i < n; ++i)
            {
                double u = (i + .5) / n;
                double side = i % 2 == 0 ? 1 : -1;
                double phase = u * Math.PI * 4;
                double delay = .32 * u + .055 * (1 + Math.Sin(i * 2.4));
                double p = Smooth((entry - delay) / .57);
                double q = Smooth((exit - .32 * (1 - u)) / .68);
                // Fold alternate strips toward the centerline, then pull the fabric out to the right.
                double sy = (.36 + .64 * p) * (1 - .945 * q);
                double dx = b.Width * q * q * .28;
                double dy = frame.CanvasSize.Y * (
                    side * plan.Reach * (1 - p) * (.78 + .22 * Math.Cos(phase))
                    + plan.Curl * q * Math.Sin(phase - exit * 7) - plan.Reach * .44 * q * q);
                moves.Add(new Affine2(1, 0, 0, sy, dx, dy + (1 - sy) * b.Center.Y));
                fades.Add(Smooth(p / .48) * (1 - Smooth((q - .55) / .45)));
            }
            output.ReplaceWithMesh(target, Mesh.Fragments(b, n, 1, moves.ToImmutable(), fades.ToImmutable()), surface);
        }
    }
}
