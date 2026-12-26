using System;
using System.Collections.Immutable;
using MakoKaraGenerator.Scripting;
using MakoKaraGenerator.Scripting.V2;

public sealed record ShardsPlan : PreparedEffect;

public sealed class Shards : IPureVisualEffect<ShardsPlan>
{
    public ShardsPlan Declare(DeclareContext source) => new();

    public void Evaluate(in TextFrame frame, ShardsPlan plan, TextOutput output)
    {
        foreach (var load in frame.LineLoads)
        {
            var line = frame.Content.GetLine(load.Line.LineId);
            if (line.TimeRange is TimeRange t && frame.TimeUs >= t.EndUs - 800000 && frame.TimeUs < t.EndUs + 400000)
                output.RequestReplacement(load.Target);
        }
    }

    public void EvaluateVisuals(in VisualFrame frame, ShardsPlan plan, VisualOutput output)
    {
        foreach (var target in frame.Replacements.GrantedTargets)
        {
            var id = target switch
            {
                TextTarget.Line line => line.Value.LineId,
                TextTarget.Family family => frame.Content.GetToken(family.Value.TokenId).LineId,
                TextTarget.Base basic => frame.Content.GetToken(basic.Value.TokenId).LineId,
                TextTarget.Cluster cluster => frame.Content.GetToken(cluster.Value.TokenId).LineId,
                _ => default
            };
            var duration = frame.Content.GetLine(id).TimeRange;
            double age = duration is TimeRange t ? (frame.TimeUs - t.EndUs + 800000) / 1200000.0 : 0;
            var surface = frame.TextSurfaces.Get(target, TextSurfaceParts.All);
            var bounds = surface.Bounds;
            if (bounds.Width <= 0 || bounds.Height <= 0) bounds = new Rect2(0, 0, 1, 1);
            double d = frame.CanvasSize.Y / 1080;
            var move = ImmutableArray.CreateBuilder<Affine2>();
            var alpha = ImmutableArray.CreateBuilder<double>();
            for (int i = 0; i < 24; ++i)
            {
                double phase = i * 2.39996;
                double p = Math.Clamp((age - (i % 8) * .036) / .735, 0, 1);
                double shift = p * p * d;
                move.Add(Affine2.Translation((88 * Math.Cos(phase) + 42 * (i % 8 - 3.5)) * shift,
                    (146 * Math.Sin(phase) + 118 * (i / 8 - 1) - 110) * shift));
                alpha.Add(1 - p * p * p);
            }
            output.ReplaceWithMesh(target, Mesh.Fragments(bounds, 8, 3, move.ToImmutable(), alpha.ToImmutable()), surface);
        }
    }
}
