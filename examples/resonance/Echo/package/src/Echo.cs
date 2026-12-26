using System;
using MakoKaraGenerator.Scripting;
using MakoKaraGenerator.Scripting.V2;

public sealed record EchoPlan : PreparedEffect;

public sealed class Echo : IPureVisualEffect<EchoPlan>
{
    public EchoPlan Declare(DeclareContext source)
    {
        if (source.ProjectDurationUs is null || source.ProjectDurationUs > 3000000) source.DeclareCut(3000000);
        source.DeclareHistory(5, 36000);
        return new EchoPlan
        {
            VisualOutputs = [
                new(new("echo"), VisualPrimitiveKind.TextSurface, VisualLayer.BehindText, 1024),
                new(new("mirror"), VisualPrimitiveKind.TextSurface, VisualLayer.BehindText, 4)]
        };
    }

    public void Evaluate(in TextFrame frame, EchoPlan plan, TextOutput output)
    {
        foreach (var group in frame.GroupGeometry)
            output.SetCamera(group.Target, Camera25D.Perspective(1.08, 10, 9000));
        double t = frame.TimeUs * .0000044;
        foreach (var line in frame.LineLoads)
        {
            var center = new Point2(frame.CanvasSize.X * .5, frame.CanvasSize.Y * .5);
            var flip = Transform3D.Around(center, Transform3D.RotateY(.5 * Math.Sin(t)));
            var glide = Transform3D.Translate(58 * Math.Cos(t), -36 + 15 * Math.Sin(t), 40 * Math.Cos(t));
            output.AppendTransform3D(line.Target, glide.Compose(flip));
        }
    }

    public void EvaluateVisuals(in VisualFrame frame, EchoPlan plan, VisualOutput output)
    {
        foreach (var line in frame.FinalGeometry.Lines)
        {
            var surface = frame.TextSurfaces.Get(line.Target);
            var box = surface.Bounds;
            if (box.Width <= 0 || box.Height <= 0) continue;
            output.DrawAfterimages(new("echo"), surface, 5, 36000, .46);
            output.DrawTextSurface(new("mirror"), surface, new Affine2(1, 0, 0, -.52, 0, 1.52 * box.Bottom + 9), .19);
            break;
        }
    }
}
