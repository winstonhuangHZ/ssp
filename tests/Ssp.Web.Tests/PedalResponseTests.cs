using Ssp.Core;
using Ssp.Core.Analysis;
using Ssp.Core.Chains;
using Ssp.Core.Netlist;
using Ssp.Core.Parts;
using Ssp.Web.Components;
using Ssp.Web.Library;

namespace Ssp.Web.Tests;

// Exercise the same pot edits and transient solver as Listen. A small-signal sweep alone
// cannot detect a gate that never opens, a stuck oscillator or a reversed envelope.
public class PedalResponseTests
{
    const int Rate = 12000;

    static string Pedal(string id) => Assert.IsType<LibraryCircuit>(CircuitLibrary.Named(id)).Netlist;

    [Theory]
    [InlineData("compressor-optical", 5)]
    [InlineData("eq-three-band", 4)]
    [InlineData("auto-wah", 3)]
    [InlineData("auto-swell", 3)]
    [InlineData("tremolo", 2)]
    [InlineData("noise-gate", 3)]
    [InlineData("phaser-four-stage", 3)]
    public void PedalHasNamedControlsAndRunsAloneAndInTheAmp(string id, int count)
    {
        var text = Pedal(id);
        var knobs = DirectiveParser.Parse(text).Directives.Knobs;
        Assert.Equal(count, knobs.Count);
        var names = Assert.Single(CircuitNotes.All, n => n.FileName == id + ".cir").KnobNames;
        Assert.Equal(count, names.Length);
        Assert.All(names, name => Assert.False(string.IsNullOrWhiteSpace(name)));
        var chain = VirtualAmp.Preset.Select(p => new ChainStage(p.Key,
            CircuitLibrary.Blocks.Single(b => b.FileName == p.Value).Netlist))
            .Prepend(new ChainStage("pedal", text)).ToArray();
        foreach (var netlist in new[] { text, Chain.Compose(chain) })
        {
            var run = Runner.Run(netlist, new RunOptions());
            Assert.DoesNotContain(run.Diagnostics, d => d.Severity == Severity.Error);
            Assert.NotNull(run.FrequencyResponse);
        }
    }

    static double[] Tone(string text, double hz = 400, double peak = 0.05, int ms = 200)
    {
        var circuit = NetlistLoader.Load(text);
        Assert.DoesNotContain(circuit.Diagnostics, d => d.Severity == Severity.Error);
        Assert.Empty(Pot.Apply(circuit));
        var input = Enumerable.Range(0, Rate * ms / 1000)
            .Select(i => peak * Math.Sin(2 * Math.PI * hz * i / Rate)).ToArray();
        var samples = Analyses.Render(circuit, input, Rate, 1);
        Assert.Equal(input.Length, samples.Length);
        Assert.True(samples.All(double.IsFinite));
        return samples;
    }

    static double Rms(double[] samples, int startMs = 150, int durationMs = 50) =>
        Math.Sqrt(samples.Skip(startMs * Rate / 1000).Take(durationMs * Rate / 1000).Average(x => x * x));

    [Fact]
    public void OpticalCellReducesTheLevelDifferenceAndBlendCanReturnToDry()
    {
        var text = Pedal("compressor-optical");
        var weak = Rms(Tone(text, peak: 0.01));
        var strong = Rms(Tone(text, peak: 0.1));
        Assert.InRange(strong / weak, 1.2, 7);
        var dry = Knobs.Turn(text, "RV4", 0);
        Assert.InRange(Rms(Tone(dry, peak: 0.1)) / Rms(Tone(dry, peak: 0.01)), 9.9, 10.1);
    }

    [Fact]
    public void EqualizerIsFlatAtCentreAndEachBandCanBoostAndCut()
    {
        var text = Knobs.Turn(Pedal("eq-three-band"), "RV2", 0.5);
        foreach (var (knob, hz) in new[] { ("RV1", 60), ("RV2", 800), ("RV3", 4000) })
        {
            var flat = Rms(Tone(text, hz));
            Assert.InRange(flat, 0.034, 0.036);
            Assert.True(Rms(Tone(Knobs.Turn(text, knob, 1), hz)) > 1.6 * flat);
            Assert.True(Rms(Tone(Knobs.Turn(text, knob, 0), hz)) < 0.75 * flat);
        }
        var boost = Knobs.Turn(text, "RV2", 1);
        Assert.True(Rms(Tone(Knobs.Turn(boost, "RV4", 0.5), 800)) >
            1.5 * Rms(Tone(Knobs.Turn(boost, "RV4", 0), 800)));
    }

    [Fact]
    public void AStrongerPickOpensTheWahFilter()
    {
        var text = Pedal("auto-wah");
        var soft = Rms(Tone(text, 1400, 0.005));
        var hard = Rms(Tone(text, 1400, 0.08));
        Assert.True(hard > 32 * soft && hard > 0.01);
    }

    [Fact]
    public void SwellSoftensThePickAndRiseSetsTheTime()
    {
        var text = Pedal("auto-swell");
        var slow = Tone(Knobs.Turn(text, "RV1", 0.8));
        var fast = Tone(Knobs.Turn(text, "RV1", 0.05));
        Assert.True(Rms(slow) > 4 * Rms(slow, 0, 10));
        Assert.True(Rms(fast, 20, 20) > 2 * Rms(slow, 20, 20));
        Assert.True(Rms(fast) > 0.03);
    }

    [Fact]
    public void GateRejectsQuietNotesAndPassesLoudOnes()
    {
        var text = Pedal("noise-gate");
        Assert.True(Rms(Tone(text, peak: 0.001)) < 0.0001);
        Assert.InRange(Rms(Tone(text)), 0.03, 0.036);
    }

    [Theory]
    [InlineData("noise-gate")]
    [InlineData("auto-swell")]
    public void DefaultPickOpensTheEnvelope(string id)
    {
        var circuit = NetlistLoader.Load(Pedal(id));
        Assert.Empty(Pot.Apply(circuit));
        var (samples, rate) = new SampleChoice().Samples();
        var wet = Analyses.Render(circuit, samples, rate, 1);
        var ratio = Math.Sqrt(wet.Sum(x => x * x) / samples.Sum(x => x * x));
        Assert.InRange(ratio, 0.5, 1.05);
    }

    [Theory]
    [InlineData("tremolo")]
    [InlineData("phaser-four-stage")]
    public void ModulationMovesAndStopsAtZeroDepth(string id)
    {
        var text = Pedal(id);
        static double Swing(double[] y)
        {
            var windows = Enumerable.Range(2, 38).Select(i => Rms(y, i * 10, 10)).ToList();
            return windows.Max() / windows.Min();
        }
        Assert.True(Swing(Tone(text, ms: 400)) > 1.5);
        Assert.InRange(Swing(Tone(Knobs.Turn(text, "RV2", 0), ms: 400)), 1, 1.02);
    }
}
