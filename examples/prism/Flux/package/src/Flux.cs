using System;
using MakoKaraGenerator.Scripting;
using MakoKaraGenerator.Scripting.V2;

public sealed record FluxData(
    GraphResource Burst, Float2Slot Top, Float2Slot Bottom, Float4Slot Strike,
    MaterialValue Pending, MaterialValue Done,
    double Amplitude, double Shear, double Radiance, double Tail, double Dye) : PreparedEffect;

public sealed class Flux : IPureKaraokeEffect<FluxData>
{
    public FluxData Declare(DeclareContext source)
    {
        var graph = source.Resources.Graph("tracer");
        var p = source.Parameters;
        return new(graph, graph.Float2("burst", "topHit"), graph.Float2("burst", "bottomHit"),
            graph.Float4("burst", "strike"),
            MaterialValue.Solid(new ColorRgba(.69, .61, 1, 1)),
            MaterialValue.Solid(new ColorRgba(.12, 1, .89, 1)),
            p.GetNumber("amplitude"), p.GetNumber("shear"), p.GetNumber("radiance"),
            p.GetNumber("tail"), p.GetNumber("dye"));
    }

    // Follow the same two analytic steps as the rendered family, in declaration order.
    private static Point2 Project(GeometrySample glyph, Point2 point, double amp, double freq, double phase, double skew)
    {
        var pivot = glyph.AdvanceBounds.Center;
        double y = point.Y + amp * Math.Sin((point.X-pivot.X)*freq + phase);
        return glyph.MapPoint(new Point2(point.X + skew*(y-pivot.Y), y));
    }

    public void Evaluate(in TextFrame frame, FluxData data, TextOutput output)
    {
        foreach (var token in frame.Geometry)
        {
            var glyph = token.FamilyGeometry;
            if (!glyph.CanTransformIndependently) continue;
            var target = token.WithRuby;
            if (data.Dye > 0)
            {
                output.AddMaterialLayer(target, TextState.Unsung, MaterialPart.Fill, data.Pending, BlendMode.Normal, data.Dye);
                output.AddMaterialLayer(target, TextState.Sung, MaterialPart.Fill, data.Done, BlendMode.Normal, data.Dye);
            }
            var sweep = frame.Sweep.Get(target);
            if (!sweep.IsAvailable || sweep.InGap || sweep.Progress <= 0 || sweep.Progress >= 1) continue;
            double progress = sweep.Progress;
            double pulse = Math.Sin(Math.PI * progress);
            double amp = data.Amplitude * pulse;
            double freq = 4.2 / Math.Max(60, glyph.AdvanceBounds.Height);
            double phase = 3.6 - 6.3 * progress;
            double skew = -data.Shear * Math.Sin(2*Math.PI*progress);
            if (data.Amplitude > 0) output.AppendDeformer(target, Deform.Wave(amp, freq, phase));
            if (data.Shear > 0) output.AppendDeformer(target, Deform.Shear(skew, 0));
            if (data.Radiance <= 0) continue;
            foreach (var cluster in token.Clusters)
            {
                if (cluster.Target.RubyId is not null || !frame.Shapes.TryGetOutline(cluster, out var ink)
                    || sweep.Position.X < ink.Bounds.Left || sweep.Position.X > ink.Bounds.Right) continue;
                var spans = sweep.GetInkSpans(cluster);
                if (spans.IsEmpty) continue;
                var a = Project(glyph, spans[0].Center, amp, freq, phase, skew);
                var b = Project(glyph, spans[spans.Length-1].Center, amp, freq, phase, skew);
                var binding = output.AppendGraph(target, data.Burst, 1);
                binding.Set(data.Top, a.X, a.Y);
                binding.Set(data.Bottom, b.X, b.Y);
                binding.Set(data.Strike, data.Radiance * Math.Sqrt(pulse), data.Tail, sweep.Direction,
                    spans.Length > 1 ? 1 : 0);
                break;
            }
        }
    }
}
