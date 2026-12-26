using System;
using System.Collections.Immutable;
using MakoKaraGenerator.Scripting;
using MakoKaraGenerator.Scripting.V2;

public sealed record FireflyPlan(double Wind, double Rise, double Size) : PreparedEffect;

public sealed class Firefly : IPureVisualEffect<FireflyPlan>
{
    public FireflyPlan Declare(DeclareContext source)
    {
        var p = source.Parameters;
        double rate = p.GetNumber("rate");
        var range = new TimeRange(0, Math.Max(1, source.ProjectDurationUs ?? 3600000000L));
        var mint = new ParticleSpec
        {
            Color = new(.40, 1, .87, 1), LifetimeUs = 870000, SizePx = 1,
            Rendering = ParticleRenderMode.Custom, SeedStreamKey = "mint"
        };
        var gold = new ParticleSpec
        {
            Color = new(1, .78, .31, 1), LifetimeUs = 1040000, SizePx = 1,
            Rendering = ParticleRenderMode.Custom, SeedStreamKey = "amber"
        };
        return new FireflyPlan(p.GetNumber("wind"), p.GetNumber("rise"), p.GetNumber("size"))
        {
            Particles = new ParticleSchedule([
                new CursorEmissionPlan(new("ember"), new([new(range, rate * .56, rate * .56)], [range]),
                    mint, CursorAnchorMode.AdvanceCenter, BridgePolicy.Jump)
                {
                    Source = EmitterSource.GlyphInterior(), Attachment = Attachment.FollowTarget, Space = ParticleSpace.Local
                },
                new CursorEmissionPlan(new("spark"), new([new(range, rate * .44, rate * .44)], [range]),
                    gold, CursorAnchorMode.AdvanceCenter, BridgePolicy.Jump)
                {
                    Source = EmitterSource.SweepInk(), Attachment = Attachment.DetachAtBirth
                }], []),
            VisualOutputs = [new(new("dust"), VisualPrimitiveKind.Dots, OverlayLayer.AboveText),
                new(new("shine"), VisualPrimitiveKind.Segments, OverlayLayer.AboveText)]
        };
    }

    public void Evaluate(in TextFrame frame, FireflyPlan plan, TextOutput output)
    {
        foreach (var t in frame.Presentations.TokensInBinding)
        {
            output.SetFill(t.WithRuby, TextState.Unsung, MaterialValue.Solid(new ColorRgba(.70, .97, .89, 1)));
            output.SetFill(t.WithRuby, TextState.Sung, MaterialValue.Solid(new ColorRgba(1, .83, .38, 1)));
            if (t.Performance.IsCurrent && t.Performance.Progress is double p)
                foreach (var g in frame.Geometry)
                    if (g.WithRuby == t.WithRuby && g.FamilyGeometry.CanTransformIndependently)
                    {
                        output.AppendTransform(t.WithRuby, Affine2.Translation(0,
                            -.09 * g.BaseGeometry.AdvanceBounds.Height * Math.Sin(Math.PI * p)));
                        break;
                    }
        }
    }

    public void EvaluateVisuals(in VisualFrame frame, FireflyPlan plan, VisualOutput output)
    {
        var dots = ImmutableArray.CreateBuilder<Dot>();
        var stars = ImmutableArray.CreateBuilder<Segment>();
        double h = frame.CanvasSize.Y;
        foreach (var light in frame.Particles.Alive)
        {
            long age = frame.TimeUs - light.BirthUs;
            double u = age / (double)(light.DeathUs - light.BirthUs);
            double phase = (light.BirthUs % 987653) * .000117;
            double flicker = .7 + .30 * Math.Sin(15 * u + phase);
            double a = flicker * Math.Min(1, 12 * u) * (1 - u * u);
            if (a < .015) continue;
            bool spark = light.Id.EmitterId.Value == "spark";
            double size = plan.Size * h / 1080 * (.7 + .3 * Math.Cos(phase)) * (.44 + a);
            var drift = Motion.CurlNoise(light.Position, h * .003, 1.6, age, (uint)(light.BirthUs % 65521));
            double x = drift.X + h * u * (plan.Wind + .053 * Math.Sin(phase));
            double y = drift.Y - h * plan.Rise * u * (.72 + .28 * Math.Cos(phase)) * (spark ? 1.25 : .7);
            var center = new Point2(x, y);
            double r = spark ? 1 : .32, b = spark ? .21 : .83;
            dots.Add(new(center, size * 1.2, new(r, .87, b, a * .10)));
            dots.Add(new(center, size * .6, new(r, .92, b, a * .25)));
            dots.Add(new(center, size * .26, new(r, 1, b, a)));
            dots.Add(new(center, size * .14, new(1, 1, .92, a)));
            if (spark)
            {
                double dx = size * .72, dy = size * 1.35;
                stars.Add(new(new(x - dx, y), new(x + dx, y), size * .14, new(1, .94, .72, a)));
                stars.Add(new(new(x, y - dy), new(x, y + dy), size * .11, new(1, .90, .6, a)));
            }
            if (dots.Count >= 1600) break;
        }
        if (dots.Count > 0) output.DrawDots(new("dust"), dots.ToImmutable(), OverlayLayer.AboveText);
        if (stars.Count > 0) output.DrawSegments(new("shine"), stars.ToImmutable(), OverlayLayer.AboveText);
    }
}
