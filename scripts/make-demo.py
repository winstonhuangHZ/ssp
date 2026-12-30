#!/usr/bin/env python3
"""Write src/Ssp.Web/wwwroot/demo: the landing page audio and its playback gains.

Usage: scripts/make-demo.py [--ssp "<command>"]
Needs: the ssp command (default: dotnet run), ffmpeg with an MP3 encoder.

Each sound is a circuit of circuits/library with its knobs as the file sets them. The input is two bundled samples,
the riff and then the chord. Each pedal goes through the same cabinet. Store the gain used before encoding,
so the scope can undo the listening adjustment without changing the playback volume.
"""
import argparse
import json
import math
import pathlib
import shlex
import subprocess
import tempfile
import wave

ROOT = pathlib.Path(__file__).resolve().parent.parent
AUDIO = ROOT / "src/Ssp.Web/Audio"
OUT = ROOT / "src/Ssp.Web/wwwroot/demo"
CABINET = ROOT / "models/ir/cab-1x12.wav"
CIRCUITS = {
    "boost": "clean-boost", "overdrive": "overdrive-808", "distortion": "distortion-rat", "fuzz": "fuzz-face-si",
    "compressor": "compressor-optical", "eq": "eq-three-band", "gate": "noise-gate", "wah": "auto-wah",
    "swell": "auto-swell", "tremolo": "tremolo", "phaser": "phaser-four-stage",
}

RATE = 44100
LOUDNESS = 0.11  # RMS of each sound
PEAK = 0.89
WAVE = (640, 200)  # the view box of a wave


def read(path):
    with wave.open(str(path)) as w:
        assert w.getnchannels() == 1 and w.getframerate() == RATE, path
        size, data = w.getsampwidth(), w.readframes(w.getnframes())
    full = 1 << (8 * size - 1)
    return [int.from_bytes(data[i:i + size], "little", signed=True) / full for i in range(0, len(data), size)]


def write(path, samples):
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(b"".join(round(max(-1, min(1, s)) * 32767).to_bytes(2, "little", signed=True) for s in samples))


def mp3(path, samples, work):
    rms = math.sqrt(sum(s * s for s in samples) / len(samples))
    # NOTE: The dry guitar has high, short peaks, so the peak can set its level and not the loudness.
    gain = min(LOUDNESS / rms, PEAK / max(map(abs, samples)))
    write(work / "level.wav", [s * gain for s in samples])
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", work / "level.wav", "-codec:a", "libmp3lame", "-b:a", "96k",
                    "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", path], check=True)
    return gain


def path_of(points):
    return "M" + "L".join(f"{x:.1f} {y:.1f}" for x, y in points)


def svg(width, height, body):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {width} {height}" fill="none" stroke="#000" '
            f'stroke-width="2" stroke-linejoin="round">\n{body}\n</svg>\n')


def response(result):
    """The frequency response from 20 Hz to 20 kHz on a logarithmic axis, 10 dB to a line."""
    width, height = WAVE
    ac = result["frequencyResponse"]
    node = next(k for k in ac["magnitudeDb"] if k.lower() == (result.get("outputNode") or "out").lower())
    points = [(f, m) for f, m in zip(ac["frequencies"], ac["magnitudeDb"][node]) if 20 <= f <= 20000]
    top = max(m for _, m in points) + 4
    x = lambda f: math.log10(f / 20) / 3 * width
    y = lambda m: (top - m) / 40 * height
    grid = "".join(f"M{x(f):.1f} 0V{height}" for f in (100, 1000, 10000))
    grid += "".join(f"M0 {y(top - 4 - d):.1f}H{width}" for d in (0, 10, 20, 30))
    curve = path_of((x(f), min(height - 1, y(m))) for f, m in points)
    return svg(width, height, f'<path stroke-opacity="0.2" stroke-width="1" d="{grid}"/>\n<path stroke-width="3" d="{curve}"/>')


def main():
    options = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    options.add_argument("--ssp", default=f"dotnet run -c Release --project {shlex.quote(str(ROOT / 'src/Ssp.Cli'))} --")
    ssp = shlex.split(options.parse_args().ssp)
    OUT.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory() as folder:
        work = pathlib.Path(folder)
        dry = read(AUDIO / "riff.wav") + read(AUDIO / "chord.wav")
        write(work / "dry.wav", dry)
        gains = {"dry": mp3(work / "dry.mp3", read(work / "dry.wav"), work)}
        for name, circuit in CIRCUITS.items():
            netlist = ROOT / f"circuits/library/{circuit}.cir"
            print(f"Rendering {name}", flush=True)
            # As in Listen, retry a failed transient solve with smaller steps.
            for steps in (1, 2, 4, 8):
                run = subprocess.run([*ssp, "render", netlist, "--in", work / "dry.wav", "--out", work / "out.wav",
                                      "--ir", CABINET, "--oversample", str(steps)], capture_output=True, text=True)
                if run.returncode == 0:
                    break
                print(run.stderr, flush=True)
                if "converge" not in run.stderr or steps == 8:
                    run.check_returncode()
            gains[name] = mp3(work / f"{name}.mp3", read(work / "out.wav"), work)
        for name in gains:
            (OUT / f"{name}.mp3").write_bytes((work / f"{name}.mp3").read_bytes())
        (OUT / "levels.json").write_text(json.dumps(gains, indent=2) + "\n")
        run = subprocess.run([*ssp, "run", ROOT / "circuits/library/overdrive-808.cir", "--json"], check=True, capture_output=True, text=True)
        (OUT / "response.svg").write_text(response(json.loads(run.stdout)))


if __name__ == "__main__":
    main()
