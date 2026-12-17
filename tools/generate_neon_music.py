"""Özgün, sözsüz synthwave döngüsü: davul, bas, akor ve arpej."""
from pathlib import Path
import wave
import numpy as np

RATE = 44100
BPM = 115
BEAT = 60 / BPM
BARS = 16
FRAMES = round(BARS * 4 * BEAT * RATE)
DEST = Path(__file__).resolve().parents[1] / "unity/RadarPlatformGame/Assets/Resources/Audio/Music/NeonMusic.wav"


def render():
    rng = np.random.default_rng(17122026)
    song = np.zeros((FRAMES, 2), dtype=np.float64)

    def add(beat, data, gain=1, pan=0):
        start = round(beat * BEAT * RATE) % FRAMES
        stereo = data[:, None] * gain * np.array([np.sqrt((1-pan)/2), np.sqrt((1+pan)/2)])
        length = min(len(data), FRAMES-start)
        song[start:start+length] += stereo[:length]
        # Son vuruşun kuyruğu başa sarılır; döngü sınırında sessiz boşluk oluşmaz.
        if length < len(data): song[:len(data)-length] += stereo[length:]

    def tone(note, seconds, kind):
        t = np.arange(round(seconds*RATE)) / RATE
        f = 440 * 2 ** ((note-69)/12)
        phase = 2*np.pi*f*t
        if kind == "bass":
            sound = np.sin(phase) + .22*np.sin(phase*2) + .08*np.sin(phase*3)
            env = np.minimum(t/.005, 1)*np.minimum((seconds-t)/.035, 1)*np.exp(-t*2)
        elif kind == "pad":
            sound = .6*np.sin(phase)+.22*np.sin(phase*1.002)+.15*np.sin(phase*2)
            env = np.minimum(t/.10, 1)*np.minimum((seconds-t)/.18, 1)
            # Davul vuruşuna nefes bırakan hafif ritmik ses zarfı.
            env *= .55 + .45*np.minimum((t % BEAT)/.14, 1)
        else:
            sound = np.sin(phase)+.23*np.sin(phase*2)+.09*np.sin(phase*4)
            env = np.minimum(t/.004, 1)*np.minimum((seconds-t)/.035, 1)*np.exp(-t*9)
        return sound * env

    # D minör, Si bemol, Fa, Do: iki ölçüde bir akor değişir.
    roots = [38, 34, 41, 36]
    chords = [[62,65,69], [58,62,65], [60,65,69], [60,64,67]]
    for bar in range(BARS):
        group = (bar//2) % 4
        for n in chords[group]: add(bar*4, tone(n, 4*BEAT+.18, "pad"), .045, (n % 3-1)*.35)
        for step in range(8):
            beat = bar*4+step*.5
            bass = roots[group] + (12 if step in (3,7) else 0)
            add(beat, tone(bass, BEAT*.43, "bass"), .20)
            arp = chords[group][[0,1,2,1,0,2,1,2][step]] + 12
            add(beat+.25, tone(arp, BEAT*.68, "arp"), .085, .45 if step % 2 else -.45)
            add(beat+.25+.375, tone(arp, BEAT*.5, "arp"), .025, -.35 if step % 2 else .35)
        for beat in range(4):
            t = np.arange(round(.27*RATE))/RATE
            phase = 2*np.pi*(48*t + 100*.025*(1-np.exp(-t/.025)))
            kick = np.sin(phase)*np.exp(-t*18)*np.minimum(t/.002,1)
            add(bar*4+beat,kick,.45)
            if beat % 2:
                t = np.arange(round(.17*RATE))/RATE
                noise = rng.uniform(-1,1,len(t))
                snap = (noise*.65+np.sin(2*np.pi*185*t)*.35)*np.exp(-t*30)*np.minimum(t/.002,1)
                add(bar*4+beat,snap,.17)
        for step in range(16):
            t = np.arange(round(.035*RATE))/RATE
            noise = rng.uniform(-1,1,len(t)); high = noise-np.roll(noise,1)
            hat = high*np.exp(-t*120)*np.minimum(t/.001,1)
            add(bar*4+step*.25,hat,.022 if step % 2 else .035,.25 if step % 2 else -.25)
    # Yumuşak doygunluk ve tepe sınırı; oyun efektlerine dinamik alan kalır.
    song = np.tanh(song*1.3)
    song *= .78 / np.max(np.abs(song))
    return np.rint(song*32767).astype('<i2')


def render_tension():
    # Ana müziğin akorları ve ölçü uzunluğu aynıdır. Yaklaşınca hızlı nabız ve
    # gergin arpejler duyulur; ana ritim ve ses perdesi değişmez.
    rng = np.random.default_rng(17122027)
    layer = np.zeros((FRAMES, 2))
    chords = [[62,65,69], [58,62,65], [60,65,69], [60,64,67]]
    def add(beat, data, gain, pan):
        start = round(beat * BEAT * RATE) % FRAMES
        stereo = data[:, None] * gain * np.array([np.sqrt((1-pan)/2),np.sqrt((1+pan)/2)])
        size = min(len(data), FRAMES-start)
        layer[start:start+size] += stereo[:size]
        if size < len(data): layer[:len(data)-size] += stereo[size:]
    for bar in range(BARS):
        chord = chords[(bar//2) % 4]
        for step in range(16):
            t = np.arange(round(.21*RATE))/RATE
            note = chord[[0,2,1,2][step%4]] + (12 if step%4<2 else 24)
            f = 440*2**((note-69)/12)
            envelope = np.minimum(t/.003,1)*np.minimum((.21-t)/.025,1)*np.exp(-t*17)
            phase = 2*np.pi*f*t
            pulse = (np.sin(phase)+.28*np.sin(phase*2)+.09*np.sin(phase*3))*envelope
            add(bar*4+step*.25,pulse,.14,-.45 if step%2 else .45)
            if step%4 in (0,2):
                t = np.arange(round(.17*RATE))/RATE
                throb = np.sin(2*np.pi*65*t)*np.exp(-t*26)*np.minimum(t/.004,1)
                add(bar*4+step*.25,throb,.22,0)
        # Hafif stereo yükseliş dokusu; siren veya ani yüksek ses kullanılmaz.
        t = np.arange(round(4*BEAT*RATE))/RATE
        noise = rng.uniform(-1,1,len(t)); air = noise-np.roll(noise,1)
        env = np.sin(np.pi*t/(4*BEAT))**2
        add(bar*4,air*env,.014,(-1)**bar*.7)
    layer = np.tanh(layer*1.5)
    layer *= .65/np.max(np.abs(layer))
    return np.rint(layer*32767).astype('<i2')


if __name__ == "__main__":
    DEST.parent.mkdir(parents=True, exist_ok=True)
    for name, song in [('NeonMusic',render()),('NeonTension',render_tension())]:
        with wave.open(str(DEST.with_name(name+'.wav')), "wb") as output:
            output.setparams((2,2,RATE,0,"NONE","not compressed"));output.writeframes(song.tobytes())
        print(f"{name}: {len(song)/RATE:.2f}s, {BPM} BPM, stereo, peak={np.max(np.abs(song.astype(float)))/32767:.3f}")
