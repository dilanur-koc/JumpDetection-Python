"""Sound çıktılarından oyun WAV'ları hazırlar; özgün kayıtlar değişmeden saklanır."""
import argparse
from pathlib import Path
import wave

import numpy as np

ROOT = Path(__file__).resolve().parents[1]
AUDIO = ROOT / 'unity/RadarPlatformGame/Assets/Resources/Audio'


def prepare(source, target, *, mono, peak_limit, rms_limit):
    with wave.open(str(source), 'rb') as clip:
        if clip.getsampwidth() != 2:
            raise ValueError('PCM16 WAV bekleniyor')
        rate = clip.getframerate()
        data = np.frombuffer(clip.readframes(clip.getnframes()), '<i2').reshape(-1, clip.getnchannels()).astype(float) / 32768
    if mono:
        data = data.mean(axis=1, keepdims=True)
    if rate != 44100:
        # Model çıktısı 48 kHz olabilir. Kaynak kayıt korunur; oyun kopyası 44,1 kHz'dir.
        index = np.arange(round(len(data) * 44100 / rate)) * rate / 44100
        data = np.column_stack([np.interp(index, np.arange(len(data)), data[:, channel]) for channel in range(data.shape[1])])
    peak = np.max(np.abs(data))
    rms = np.sqrt(np.mean(data * data))
    if rms < .0001:
        raise ValueError('Ses sessiz görünüyor')
    data *= min(peak_limit / peak, rms_limit / rms)
    # Çok kısa uç zarfları tıklamayı önler; efektlerin doğal kuyruğu kesilmez.
    fade = min(round(44100 * (.006 if mono else .012)), len(data) // 3)
    data[:fade] *= np.linspace(0, 1, fade)[:, None]
    data[-fade:] *= np.linspace(1, 0, fade)[:, None]
    target.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(target), 'wb') as clip:
        clip.setparams((data.shape[1], 2, 44100, 0, 'NONE', 'not compressed'))
        clip.writeframes(np.rint(data * 32767).astype('<i2').tobytes())
    print(f'{target.name}: {len(data)/44100:.2f}s, channels={data.shape[1]}, peak={np.max(np.abs(data)):.3f}, RMS={np.sqrt(np.mean(data*data)):.3f}')


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--menu', type=Path)
    parser.add_argument('--pass-sound', type=Path)
    parser.add_argument('--combo', type=Path)
    args = parser.parse_args()
    for source, target, mono, peak, rms in [
        (args.menu, AUDIO/'Music/NeonMenu.wav', False, .62, .14),
        (args.pass_sound, AUDIO/'Effects/Pass.wav', True, .48, .13),
        (args.combo, AUDIO/'Effects/Combo.wav', True, .48, .14),
    ]:
        if source:
            prepare(source, target, mono=mono, peak_limit=peak, rms_limit=rms)
