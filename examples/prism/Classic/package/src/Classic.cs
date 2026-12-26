using System;
using System.Collections.Immutable;
using MakoKaraGenerator.Scripting;
using MakoKaraGenerator.Scripting.V2;

public sealed record ClassicData(
    double PeakScale,
    double LiftPx,
    ImmutableArray<GlowValue> GlowTable) : PreparedEffect;

public sealed class Classic : IPureKaraokeEffect<ClassicData>
{
    private const int GlowSteps = 32;

    public ClassicData Declare(DeclareContext source)
    {
        double peakScale = source.Parameters.GetNumber("peakScale");
        double liftPx = source.Parameters.GetNumber("liftPx");
        double glowBlurPx = source.Parameters.GetNumber("glowBlurPx");
        double glowOpacity = source.Parameters.GetNumber("glowOpacity");
        ColorRgba glowColor = source.Parameters.GetColor("glowColor");

        ImmutableArray<GlowValue> glowTable = ImmutableArray<GlowValue>.Empty;
        if (glowBlurPx > 0.0 && glowOpacity > 0.0)
        {
            var builder = ImmutableArray.CreateBuilder<GlowValue>(GlowSteps + 1);
            for (int i = 0; i <= GlowSteps; i++)
            {
                double t = i / (double)GlowSteps;
                double opacity = Math.Clamp(glowOpacity * t, 0.0, 1.0);
                builder.Add(new GlowValue(glowColor, opacity, glowBlurPx, spreadPx: 1.5 * t));
            }
            glowTable = builder.MoveToImmutable();
        }

        return new(peakScale, liftPx, glowTable);
    }

    public void Evaluate(in TextFrame frame, ClassicData data, TextOutput output)
    {
        var tokens = frame.Presentations.TokensInBinding;
        var geometries = frame.Geometry;

        for (int i = 0; i < tokens.Length; i++)
        {
            var token = tokens[i];
            if (!token.Performance.IsCurrent || token.Performance.Progress is not { } progress)
                continue;

            double envelope = Math.Sin(Math.Clamp(progress, 0.0, 1.0) * Math.PI);
            if (envelope <= 1e-4)
                continue;

            for (int g = 0; g < geometries.Length; g++)
            {
                var geometry = geometries[g];
                if (geometry.WithRuby != token.WithRuby || !geometry.BaseGeometry.CanTransformIndependently)
                    continue;

                double scale = Math.Max(0.05, 1.0 + (data.PeakScale - 1.0) * envelope);
                Point2 pivot = geometry.BaseGeometry.AdvanceBounds.Center;
                Affine2 transform = Affine2.Translation(0.0, -data.LiftPx * envelope)
                    .Compose(Affine2.ScaleAt(scale, pivot));
                output.AppendTransform(token.WithRuby, transform);

                if (!data.GlowTable.IsEmpty)
                {
                    int bucket = Math.Clamp((int)Math.Round(envelope * GlowSteps), 1, GlowSteps);
                    output.SetGlow(token.WithRuby, TextState.Sung, data.GlowTable[bucket]);
                }
                break;
            }
        }
    }
}
