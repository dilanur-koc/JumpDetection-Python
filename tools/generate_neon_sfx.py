"""Özgün, kısa synth efektleri üretir; dış ses kaydı veya paket kullanmaz."""
import math
from pathlib import Path
import random
import struct
import wave

RATE = 44100
DEST = Path(__file__).resolve().parents[1] / "unity/RadarPlatformGame/Assets/Resources/Audio/Effects"


def effect(name, duration, start, end, noise=0, notes=None):
    rng = random.Random(name)
    data = []
    phase = 0.0
    for i in range(round(duration * RATE)):
        t = i / RATE
        u = t / duration
        frequency = start * (end / start) ** u
        if notes:
            frequency = notes[min(int(u * len(notes)), len(notes) - 1)]
        phase += 2 * math.pi * frequency / RATE
        # Yumuşak açılış/kapanış, sayısal tıklama ve sert tizleri önler.
        envelope = min(1, t / .006) * min(1, (duration - t) / .025) * math.exp(-u * 2.4)
        tone = math.sin(phase) + .18 * math.sin(phase * 2)
        value = .48 * envelope * ((1 - noise) * tone + noise * rng.uniform(-1, 1))
        data.append(max(-.8, min(.8, value)))
    return data


def write(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as output:
        output.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        output.writeframes(struct.pack("<" + "h" * len(data), *(round(v * 32767) for v in data)))


def main():
    sounds = {
        "Jump": effect("jump", .22, 320, 1120, .12),
        "Land": effect("land", .14, 135, 58, .48),
        "Bounce": effect("bounce", .36, 190, 1420, .04),
        "Hit": effect("hit", .40, 220, 48, .58),
        "Finish": effect("finish", 1.05, 523, 1047, notes=[523.25, 659.25, 783.99, 1046.5]),
        "Click": effect("click", .075, 940, 660, .03),
        "Tick": effect("tick", .09, 660, 660),
        "Go": effect("go", .28, 660, 1320, notes=[659.25, 987.77, 1318.51]),
        "Pass": effect("pass", .14, 1047, 1568),
        "Combo": effect("combo", .38, 660, 1320, notes=[659.25, 783.99, 987.77, 1318.51]),
    }
    for name, data in sounds.items():
        write(DEST / (name + ".wav"), data)
        peak = max(abs(v) for v in data)
        rms = math.sqrt(sum(v*v for v in data) / len(data))
        print(f"{name}: {len(data)/RATE:.3f}s, peak={peak:.3f}, RMS={rms:.3f}")


if __name__ == "__main__":
    main()
