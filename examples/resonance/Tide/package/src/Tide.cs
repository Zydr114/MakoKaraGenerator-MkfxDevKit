using System;
using MakoKaraGenerator.Scripting;
using MakoKaraGenerator.Scripting.V2;

public sealed record TidePlan(Signal<float> Bass, GraphHandle Ripple) : PreparedEffect;

public sealed class Tide : IPureKaraokeEffect<TidePlan>
{
    public TidePlan Declare(DeclareContext source) =>
        new(source.Audio.Mix.Band(40, 140).AttackRelease(24, 140).Clamp(), source.Resources.GetGraph("ripple"));

    public void Evaluate(in TextFrame frame, TidePlan plan, TextOutput output)
    {
        var bass = plan.Bass.Sample(frame.TimeUs);
        var phase = frame.Audio.Rhythm.Phase(frame.TimeUs);
        double accent = phase is double p ? Math.Exp(-8 * p) * frame.Audio.Rhythm.Confidence(frame.TimeUs) : 0;
        int index = 0;
        foreach (var family in frame.Geometry)
        {
            var target = family.WithRuby;
            double wave = Math.Cos(frame.TimeUs * .000005 - index++ * .74);
            output.SetFill(target, TextState.Unsung, MaterialValue.Solid(new ColorRgba(.62, .84, 1, 1)));
            output.SetFill(target, TextState.Sung, MaterialValue.Solid(new ColorRgba(.98, .85, .5, 1)));
            if (!family.FamilyGeometry.CanTransformIndependently || bass is null) continue;
            output.AppendTransform(target, Affine2.Translation(0, -12 * bass.Value * (1 + wave) - 6 * accent));
            output.BindGraph(target, new GraphBindingValue(plan.Ripple, ParameterValues.Empty,
                GraphUniformValues.Empty, GraphTransformValues.Empty));
        }
    }
}
