using System;
using System.Collections.Immutable;
using MakoKaraGenerator.Scripting;
using MakoKaraGenerator.Scripting.V2;

public sealed record KitePlan(Mesh2D Wing, Mesh2D Bow, double Size, double Jump,
    double Tail, double Spring) : PreparedEffect;

public sealed class Kite : IPureKaraokeEffect, IPureVisualEffect
{
    static Vertex2 V(double x,double y, ColorRgba c) => new(new(x,y),default,c);

    public PreparedEffect Declare(DeclareContext source)
    {
        var cream=new ColorRgba(1,.97,.75,1);
        var apricot=new ColorRgba(1,.64,.12,1);
        var red=new ColorRgba(1,.17,.14,1);
        var cherry=new ColorRgba(.85,.045,.23,1);
        var wing=new Mesh2D([
            V(0,-1,cream),V(.92,-.16,cream),V(0,0,cream),
            V(0,-1,red),V(0,0,red),V(-.92,-.16,red),
            V(0,0,cherry),V(.92,-.16,cherry),V(0,1.24,cherry),
            V(0,0,apricot),V(0,1.24,apricot),V(-.92,-.16,apricot)
        ],[0,1,2,3,4,5,6,7,8,9,10,11]);
        var bow=new Mesh2D([
            V(-.28,-.24,red),V(0,0,apricot),V(-.28,.24,red),
            V(.28,-.24,apricot),V(.28,.24,apricot),V(0,0,cream)
        ],[0,1,2,3,4,5]);
        var p=source.Parameters;
        return new KitePlan(wing,bow,p.GetNumber("size"),p.GetNumber("jump"),
            p.GetNumber("tail"),p.GetNumber("spring"))
        {
            VisualOutputs=[
                new(new("tail"),VisualPrimitiveKind.Ribbon,VisualLayer.AboveText,40),
                new(new("bows"),VisualPrimitiveKind.Instances,VisualLayer.AboveText,18),
                new(new("kite"),VisualPrimitiveKind.Instances,VisualLayer.AboveText,12)
            ]
        };
    }

    public void Evaluate(in TextFrame frame, PreparedEffect data, TextOutput output)
    {
        var d=(KitePlan)data;
        foreach(var t in frame.Presentations.TokensInBinding)
        {
            output.SetFill(t.WithRuby,TextState.Unsung,MaterialValue.Solid(new ColorRgba(.81,.91,1,1)));
            output.SetFill(t.WithRuby,TextState.Sung,MaterialValue.Solid(new ColorRgba(1,.68,.2,1)));
            if (!t.Performance.IsCurrent || t.Performance.Progress is not { } p || d.Spring<=0) continue;
            foreach(var g in frame.Geometry)
            {
                if (g.WithRuby!=t.WithRuby || !g.FamilyGeometry.CanTransformIndependently) continue;
                var box=g.FamilyGeometry.AdvanceBounds;
                double pulse=d.Spring*Math.Sin(Math.PI*p);
                output.AppendDeformer(t.WithRuby,Deform.Bulge(box.Center,Math.Max(1,box.Height),pulse));
                output.AppendDeformer(t.WithRuby,Deform.Shear(-.32*pulse,0));
                break;
            }
        }
    }

    static Affine2 Place(Point2 anchor, double size, double angle)
    {
        double x=size*Math.Cos(angle), y=size*Math.Sin(angle);
        return new(x,y,-y,x,anchor.X,anchor.Y);
    }

    public void EvaluateVisuals(in VisualFrame frame, PreparedEffect data, VisualOutput output)
    {
        var d=(KitePlan)data;
        foreach(var t in frame.FinalGeometry.Presentations.TokensInBinding)
        {
            if(!t.Performance.IsCurrent || t.Performance.Progress is not { } p) continue;
            foreach(var g in frame.FinalGeometry.Tokens)
            {
                if (t.WithRuby!=g.WithRuby) continue;
                var box=g.FamilyGeometry.AdvanceBounds;
                double x=g.ProgressPath?.At(p,CursorAnchorMode.AdvanceCenter).X ?? box.Left+box.Width*p;
                double ceiling=box.Top;
                foreach (var neighbor in frame.FinalGeometry.Tokens)
                    if(neighbor.WithRuby.BindingId==t.BindingId && neighbor.FamilyGeometry.InkBounds is { } ink)
                        ceiling=Math.Min(ceiling,ink.Top);
                var top=g.FamilyGeometry.MapPoint(new Point2(x,ceiling));
                double phase=frame.TimeUs*.000006;
                double arc=Math.Sin(Math.PI*p);
                var head=new Point2(top.X,top.Y-1.5*d.Size-7-d.Jump*arc);
                var pose=Place(head,d.Size,.54+.25*Math.Cos(Math.PI*p));
                var end=pose.Map(new Point2(0,1.22));
                var tail=ImmutableArray.CreateBuilder<Point2>(20);
                var bows=ImmutableArray.CreateBuilder<Affine2>(3);
                for(int i=0;i<20;i++)
                {
                    double u=i/19d;
                    double wave=10*u+phase;
                    var point=new Point2(end.X-d.Tail*u,end.Y+d.Size*(.18*u+.41*Math.Sin(wave)*Math.Sqrt(u)));
                    tail.Add(point);
                    if(i==5 || i==11 || i==17)
                        bows.Add(Place(point,d.Size*(1.1-.43*u),-.54*Math.Cos(wave)));
                }
                output.DrawRibbon(new("tail"),tail.ToImmutable(),.11*d.Size,new ColorRgba(1,.82,.32,.96));
                output.DrawInstances(new("bows"),d.Bow,bows.ToImmutable());
                output.DrawInstances(new("kite"),d.Wing,ImmutableArray.Create(pose));
                return;
            }
        }
    }
}
