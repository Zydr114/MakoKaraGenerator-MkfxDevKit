using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using MakoKaraGenerator.Scripting;
using MakoKaraGenerator.Scripting.V2;

public sealed record MintPlan(GraphHandle Trace, double Draw, double Hold, double Erase, double Width) : PreparedEffect;

public sealed class Mint : IPureKaraokeEffect<MintPlan>
{
    public MintPlan Declare(DeclareContext source) => new(source.Resources.GetGraph("trace"),
        source.Parameters.GetNumber("drawMs")*1000, source.Parameters.GetNumber("delayMs")*1000,
        source.Parameters.GetNumber("eraseMs")*1000, source.Parameters.GetNumber("widthPx"));

    static double Ramp(double v) { v=Math.Clamp(v,0,1); return v*v*(3-2*v); }

    public void Evaluate(in TextFrame f, MintPlan d, TextOutput o)
    {
        BindingId? last=null;
        int order=0;
        foreach (var token in f.Presentations.TokensInBinding)
        {
            if (token.Performance.TimeRange is not { } time || time.EndUs <= time.StartUs) continue;
            var target=token.WithRuby;
            TokenGeometrySample? family=null;
            foreach (var t in f.Geometry) if(t.WithRuby==target) { family=t; break; }
            if (family is null || !family.FamilyGeometry.CanTransformIndependently) continue;
            if (last!=token.BindingId) { last=token.BindingId; order=0; }
            double sinceLoad=1e9, exit=0;
            foreach (var line in f.LineLoads)
                if (line.Line.BindingId==token.BindingId) {
                    sinceLoad=f.TimeUs-line.RevealTimeUs;
                    exit=line.ExitProgress;
                    break;
                }
            double stagger=Math.Min(order++,8)*Math.Min(26000,d.Draw*.095);
            double age=f.TimeUs-time.EndUs-d.Hold;
            double entry=Ramp((sinceLoad-stagger+.04*d.Draw)/d.Draw);
            double leave=Math.Max(age/d.Erase,(exit-.24)/.76);
            if (entry<=0) { o.MultiplyOpacity(target,0); continue; }
            if (leave>=1) { o.MultiplyOpacity(target,0); continue; }
            o.SetFill(target,TextState.Unsung,MaterialValue.Solid(new ColorRgba(.81,.86,1,1)));
            o.SetFill(target,TextState.Sung,MaterialValue.Solid(new ColorRgba(.23,1,.84,1)));
            o.SetGlow(target,TextState.Both,null);
            o.SetShadow(target,TextState.Both,null);
            o.SetStrokes(target,TextState.Both,Array.Empty<StrokeValue>());
            if (entry>=1 && leave<=0) continue;

            var body=ImmutableArray.CreateBuilder<Contour>();
            var notes=ImmutableArray.CreateBuilder<Contour>();
            foreach (var c in family.Clusters)
            {
                if (!f.Shapes.TryGetOutline(c,out var outline) || outline.TotalLength<=0) continue;
                var path=outline.Contours;
                foreach (var contour in path)
                    if (contour.Length>0) { if (c.Target.RubyId is null) body.Add(contour); else notes.Add(contour); }
            }
            if(body.Count==0) { o.MultiplyOpacity(target,entry*(1-Ramp(leave))); continue; }
            var pathBase=new Path2(body.ToImmutable());
            var pathRuby=notes.Count>0 ? new Path2(notes.ToImmutable()) : null;
            double fill=Ramp((entry-.58)/.42)*(1-Ramp(leave/.36));
            double progress=leave>0 ? Ramp((leave-.26)/.74) : Ramp(entry/.72);
            double dir=leave>0 ? -1 : 1;
            var samples=ImmutableArray.CreateBuilder<UniformValue>(30);
            int pairs=pathRuby is null ? 30 : 21;
            for(int i=0;i<30;i++)
            {
                var curve=i<pairs ? pathBase : pathRuby!;
                int index=i<pairs ? i : i-pairs;
                double count=i<pairs ? pairs : 30-pairs;
                var a=family.FamilyGeometry.MapPoint(curve.Sample((index+.25)/count).Position);
                var b=family.FamilyGeometry.MapPoint(curve.Sample((index+.75)/count).Position);
                samples.Add(UniformValue.Float4(a.X,a.Y,b.X,b.Y));
            }
            var head=family.FamilyGeometry.MapPoint(pathBase.Sample(progress).Position);
            var sweep=f.Sweep.Get(target);
            double sung=sweep.IsAvailable ? sweep.Progress : token.Performance.IsSung ? 1 : 0;
            var uniforms=new GraphUniformValues(new KeyValuePair<(string,string),UniformValue>[] {
                new(("trace","pen"),UniformValue.Array(samples.ToImmutable())),
                new(("trace","state"),UniformValue.Float4(progress,dir,fill,d.Width)),
                new(("trace","tip"),UniformValue.Float4(head.X,head.Y,pairs,sung))
            });
            o.BindGraph(target,new GraphBindingValue(d.Trace,ParameterValues.Empty,uniforms,GraphTransformValues.Empty));
        }
    }
}
