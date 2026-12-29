namespace Ssp.Web.Library;

/// <summary>What a library circuit does, in one line for a reader who does not know the circuit, and the group that the gallery shows it in.</summary>
public sealed record CircuitNote(string FileName, string Group, string Text, params string[] KnobNames);

/// <summary>The gallery's order: the simplest group and the simplest circuit come first.</summary>
public static class CircuitNotes
{
    /// <summary>One note for each file in <c>circuits/library/</c>.</summary>
    public static IReadOnlyList<CircuitNote> All { get; } =
    [
        new("clean-boost.cir", "Boosts", "One transistor. The simplest circuit here.", "Volume"),
        new("boost-mosfet-2n7000.cir", "Boosts", "One MOSFET, which loads the pickups very little.", "Gain", "Volume"),
        new("gain-two-stage-tl072.cir", "Boosts", "Two op-amp stages, one after the other, for a lot of clean gain."),
        new("overdrive-808.cir", "Overdrive and Distortion", "Diodes in the op-amp's feedback clip softly, and the mids stand out.", "Drive", "Tone", "Level"),
        new("overdrive-mosfet-2n7000.cir", "Overdrive and Distortion", "MOSFETs do the gain and the clipping.", "Drive", "Tone", "Volume"),
        new("clip-feedback-led-tl072.cir", "Overdrive and Distortion", "The clipping stage alone, with two red LEDs."),
        new("distortion-rat.cir", "Overdrive and Distortion", "An op-amp turned up far, then diodes that cut the peaks flat.", "Distortion", "Filter", "Volume"),
        new("fuzz-transistor-diode.cir", "Fuzz", "One transistor and two diodes.", "Volume"),
        new("fuzz-face-si.cir", "Fuzz", "Two transistors that switch almost fully on and off.", "Fuzz", "Volume"),
        new("fuzz-muff.cir", "Fuzz", "Four transistors and two rounds of clipping, for a long sustain.", "Sustain", "Tone", "Volume"),
        new("octave-up-transformer.cir", "Fuzz", "A transformer and four diodes fold the wave, so it sounds an octave higher.", "Fuzz", "Blend", "Volume"),
        new("tone-baxandall-active-tl072.cir", "Tone and Preamps", "Bass and treble knobs that cut and lift.", "Bass", "Treble"),
        new("eq-three-band.cir", "Tone and Preamps", "Cut bass rumble, add presence or move a mid boost across the neck.", "Bass", "Mid", "Treble", "Mid frequency"),
        new("buffer-bootstrap-tl072.cir", "Tone and Preamps", "Passes the signal on unchanged, so a long cable costs no treble."),
        new("preamp-tube-12ax7.cir", "Tone and Preamps", "Both halves of a 12AX7 on 300 V. That voltage kills, so this one is for the simulator.", "Gain", "Tone", "Volume"),
        new("compressor-optical.cir", "Dynamics", "Tame hard picks. Mix the dry attack back into the sustained note.", "Sustain", "Attack", "Release", "Blend", "Level"),
        new("auto-swell.cir", "Dynamics", "Fade in each picked note like a violin. Leave a gap to reset the swell.", "Rise", "Sensitivity", "Reset"),
        new("noise-gate.cir", "Dynamics", "Quiet the gaps between notes. Set the floor to keep some of the room sound.", "Threshold", "Release", "Floor"),
        new("auto-wah.cir", "Modulation and Filters", "Pick harder to sweep the resonant filter up. Let the note fade to sweep back.", "Sensitivity", "Resonance", "Decay"),
        new("tremolo.cir", "Modulation and Filters", "Pulse the volume at a steady rate. Depth at zero keeps the level steady.", "Rate", "Depth"),
        new("phaser-four-stage.cir", "Modulation and Filters", "Sweep two notches through a chord. Set Mix halfway for the deepest notches.", "Rate", "Depth", "Mix"),
    ];
}
