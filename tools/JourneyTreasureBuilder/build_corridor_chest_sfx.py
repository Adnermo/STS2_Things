#!/usr/bin/env python3
"""
Synthesize tactile physical-modeling SFX for Act 3 Journey Corridor Line's
exclusive square treasure chest: 《馆藏星盘画匣》 (Corridor Reliquary Astrolabe Coffer).

Outputs (44.1 kHz stereo PCM16 WAV + Godot 4.5.1 QOA one-shot .import):
  sfx/journey/corridor_chest_hover-01.wav
  sfx/journey/corridor_chest_hover-02.wav
  sfx/journey/corridor_chest_open-01.wav
  sfx/journey/corridor_chest_open-02.wav

Timbre palette (clearly distinct from Coastal Railway Steamer Trunk):
  - Hover: antique brass astrolabe escapement detent click + delicate stained-glass crystal ping
  - Open: rotating brass clockwork gear clicks (0.00-0.14s) -> heavy stone-and-bronze lock bolt
    clunk (0.15s) -> weighted carved walnut/stone slab lift & brass hinge resonance (0.20-0.38s) ->
    luminous stained-glass prism chime & warm celesta/harp F#m9/Aadd9 twilight shimmer ->
    heavy solid lid settle thud (0.54s) + airy cloud-sea tail.
"""

from __future__ import annotations

import hashlib
import math
import wave
from pathlib import Path

import numpy as np

ROOT = Path(r"d:\Things\Things-Workspace\STS2_Things")
SFX_DIR = ROOT / "sfx" / "journey"
SR = 44100


def _rng(seed: int) -> np.random.Generator:
    return np.random.default_rng(seed)


def _bandpass(sig: np.ndarray, lo: float, hi: float) -> np.ndarray:
    n = len(sig)
    spec = np.fft.rfft(sig)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    mask = np.exp(-0.5 * ((freqs - 0.5 * (lo + hi)) / max(20.0, 0.35 * (hi - lo))) ** 2)
    mask[(freqs < lo * 0.5) | (freqs > hi * 1.8)] *= 0.05
    return np.fft.irfft(spec * mask, n=n)


def _add_at(buf: np.ndarray, mono: np.ndarray, start_s: float, pan: float = 0.0, gain: float = 1.0):
    i0 = int(round(start_s * SR))
    if i0 >= len(buf) or i0 + len(mono) <= 0:
        return
    src_a = max(0, -i0)
    dst_a = max(0, i0)
    count = min(len(mono) - src_a, len(buf) - dst_a)
    if count <= 0:
        return
    ang = (pan * 0.5 + 0.5) * (math.pi * 0.5)
    gl = math.cos(ang) * gain
    gr = math.sin(ang) * gain
    seg = mono[src_a : src_a + count]
    buf[dst_a : dst_a + count, 0] += seg * gl
    buf[dst_a : dst_a + count, 1] += seg * gr


def _brass_detent_tick(rng: np.random.Generator, pitch_mul: float = 1.0, dur: float = 0.065) -> np.ndarray:
    t = np.arange(int(SR * dur)) / SR
    # Crisp horological escapement click + metallic bronze ring
    imp = rng.normal(0.0, 1.0, len(t)) * np.exp(-t * 220.0)
    click = _bandpass(imp, 1600.0 * pitch_mul, 5200.0 * pitch_mul) * 0.85
    ring = (
        0.55 * np.sin(2 * math.pi * 2420.0 * pitch_mul * t) * np.exp(-t * 95.0)
        + 0.32 * np.sin(2 * math.pi * 4180.0 * pitch_mul * t) * np.exp(-t * 130.0)
        + 0.22 * np.sin(2 * math.pi * 6310.0 * pitch_mul * t) * np.exp(-t * 180.0)
    )
    env = np.minimum(1.0, t / 0.0012)
    return (click + ring * 0.45) * env


def _glass_ping(freq: float, dur: float = 0.42, decay: float = 10.5) -> np.ndarray:
    t = np.arange(int(SR * dur)) / SR
    # Pure stained-glass crystal partials (1.0, 2.756, 5.404 inharmonic bell-glass ratios)
    sig = (
        1.00 * np.sin(2 * math.pi * freq * t) * np.exp(-t * decay)
        + 0.36 * np.sin(2 * math.pi * (freq * 2.756) * t) * np.exp(-t * (decay * 2.1))
        + 0.14 * np.sin(2 * math.pi * (freq * 5.404) * t) * np.exp(-t * (decay * 3.4))
    )
    env = np.minimum(1.0, t / 0.003) * np.clip((dur - t) / 0.04, 0.0, 1.0)
    return sig * env


def _stone_bolt_clunk(rng: np.random.Generator, pitch_mul: float = 1.0) -> np.ndarray:
    dur = 0.22
    t = np.arange(int(SR * dur)) / SR
    body = (
        0.90 * np.sin(2 * math.pi * (128.0 * pitch_mul + 65.0 * np.exp(-t * 48.0)) * t) * np.exp(-t * 24.0)
        + 0.48 * np.sin(2 * math.pi * 285.0 * pitch_mul * t) * np.exp(-t * 36.0)
        + 0.26 * np.sin(2 * math.pi * 640.0 * pitch_mul * t) * np.exp(-t * 58.0)
    )
    grit = _bandpass(rng.normal(0.0, 1.0, len(t)) * np.exp(-t * 42.0), 380.0, 1950.0) * 0.65
    env = np.minimum(1.0, t / 0.002)
    return (body + grit) * env


def _heavy_coffer_hinge_lift(rng: np.random.Generator, pitch_mul: float = 1.0) -> np.ndarray:
    dur = 0.36
    t = np.arange(int(SR * dur)) / SR
    # Warm antique walnut-and-bronze lid sweep + subtle stone slide resonance
    noise = rng.normal(0.0, 1.0, len(t))
    whoosh = _bandpass(noise, 260.0, 1450.0) * np.sin(math.pi * np.clip(t / dur, 0.0, 1.0)) ** 1.3
    bronze_creak = (
        0.24 * np.sin(2 * math.pi * (390.0 * pitch_mul + 115.0 * t / dur) * t)
        + 0.14 * np.sin(2 * math.pi * (795.0 * pitch_mul + 220.0 * t / dur) * t)
    ) * np.sin(math.pi * np.clip(t / dur, 0.0, 1.0)) ** 1.8 * np.exp(-t * 3.5)
    return whoosh * 0.55 + bronze_creak * 0.35


def _celesta_note(freq: float, dur: float = 1.15) -> np.ndarray:
    t = np.arange(int(SR * dur)) / SR
    # Warm celesta / antique gallery harp harmonic envelope
    sig = (
        1.00 * np.sin(2 * math.pi * freq * t) * np.exp(-t * 2.8)
        + 0.34 * np.sin(2 * math.pi * (freq * 2.0) * t) * np.exp(-t * 4.8)
        + 0.14 * np.sin(2 * math.pi * (freq * 3.0) * t) * np.exp(-t * 7.2)
        + 0.06 * np.sin(2 * math.pi * (freq * 4.01) * t) * np.exp(-t * 11.0)
    )
    atk = np.minimum(1.0, t / 0.0045)
    rel = np.clip((dur - t) / 0.08, 0.0, 1.0)
    return sig * atk * rel


def _add_gallery_reverb(stereo: np.ndarray, wet: float = 0.22) -> np.ndarray:
    """Light twilight stone gallery early reflections (clean, zero mud)."""
    out = stereo.copy()
    taps = [
        (0.019, 0.28, -0.35),
        (0.037, 0.22, 0.38),
        (0.061, 0.16, -0.25),
        (0.094, 0.12, 0.30),
        (0.138, 0.08, -0.18),
        (0.195, 0.05, 0.15),
    ]
    n = len(stereo)
    for d_s, g, cross in taps:
        d = int(round(d_s * SR))
        if d >= n:
            continue
        l_src = stereo[: n - d, 0]
        r_src = stereo[: n - d, 1]
        if cross < 0:
            out[d:, 0] += (l_src * 0.7 + r_src * 0.3) * g * wet
            out[d:, 1] += (r_src * 0.6 + l_src * 0.4) * g * wet
        else:
            out[d:, 0] += (r_src * 0.4 + l_src * 0.6) * g * wet
            out[d:, 1] += (l_src * 0.3 + r_src * 0.7) * g * wet
    return out


def synth_hover(variant: int) -> np.ndarray:
    rng = _rng(8100 + variant * 37)
    pm = 1.0 if variant == 1 else 1.045
    buf = np.zeros((int(SR * 0.26), 2), dtype=np.float64)
    # Crisp double horological astrolabe click + soft stained-glass shimmer ping
    _add_at(buf, _brass_detent_tick(rng, pm * 1.02, 0.055), 0.004, pan=-0.06, gain=0.42)
    _add_at(buf, _brass_detent_tick(rng, pm * 1.18, 0.050), 0.042, pan=0.08, gain=0.30)
    _add_at(buf, _glass_ping(1480.0 * pm, 0.20, 15.0), 0.018, pan=0.04, gain=0.14)
    _add_at(buf, _glass_ping(2217.5 * pm, 0.18, 18.0), 0.048, pan=-0.05, gain=0.09)
    buf = _add_gallery_reverb(buf, wet=0.18)
    # Normalize hover cleanly to peak -10.5 dBFS
    peak = float(np.max(np.abs(buf)))
    if peak > 1e-6:
        buf *= (10 ** (-10.5 / 20.0)) / peak
    return buf


def synth_open(variant: int) -> np.ndarray:
    rng = _rng(9200 + variant * 53)
    pm = 1.0 if variant == 1 else 1.028
    dur = 1.75
    buf = np.zeros((int(SR * dur), 2), dtype=np.float64)

    # 1. Rotating antique brass astrolabe dial escapement clicks (0.00-0.14s, accelerating!)
    for idx, ts in enumerate([0.008, 0.042, 0.072, 0.098, 0.122]):
        _add_at(
            buf,
            _brass_detent_tick(rng, pm * (0.94 + idx * 0.075), 0.055),
            ts,
            pan=-0.12 + idx * 0.06,
            gain=0.32 + idx * 0.045,
        )

    # 2. Heavy internal stone-and-bronze lock bolt release (0.145s)
    _add_at(buf, _stone_bolt_clunk(rng, pm * 0.96), 0.145, pan=0.0, gain=0.72)

    # 3. Weighted carved walnut/stone flat lid swinging open on brass hinges (0.20-0.46s)
    _add_at(buf, _heavy_coffer_hinge_lift(rng, pm), 0.195, pan=0.04, gain=0.58)

    # 4. Airy twilight cloud-sea mist whoosh + shimmering stained-glass prism burst (0.24-0.95s)
    mist_t = np.arange(int(SR * 0.85)) / SR
    mist_n = _bandpass(rng.normal(0.0, 1.0, len(mist_t)), 750.0, 4200.0)
    mist_env = np.minimum(1.0, mist_t / 0.08) * np.exp(-mist_t * 3.8)
    _add_at(buf, mist_n * mist_env, 0.235, pan=-0.10, gain=0.22)
    _add_at(buf, _bandpass(rng.normal(0.0, 1.0, len(mist_t)), 1100.0, 5600.0) * mist_env, 0.255, pan=0.12, gain=0.18)

    # 5. Luminous stained-glass crystal pings (subtle rainbow scatter, F#m9 / Aadd9 twilight voicing!)
    # F#4=370.0, A4=440.0, C#5=554.37, E5=659.25, G#5=830.61, B5=987.77, C#6=1108.73
    chord = [
        (0.245, 369.99 * pm, -0.22, 0.24, 1.20),  # F#4
        (0.275, 554.37 * pm,  0.18, 0.26, 1.18),  # C#5
        (0.310, 659.25 * pm, -0.14, 0.28, 1.15),  # E5
        (0.350, 830.61 * pm,  0.24, 0.25, 1.12),  # G#5
        (0.395, 987.77 * pm, -0.08, 0.20, 1.08),  # B5
        (0.450, 1108.73 * pm, 0.14, 0.16, 1.02),  # C#6
    ]
    for ts, f, pan, g, ndur in chord:
        _add_at(buf, _celesta_note(f, ndur), ts, pan=pan, gain=g)
        _add_at(buf, _glass_ping(f * 2.0, 0.36, 9.5), ts + 0.008, pan=-pan * 0.7, gain=g * 0.30)

    # 6. Heavy coffer lid hinge stop & settle thud (0.50s + soft secondary settle 0.64s)
    _add_at(buf, _stone_bolt_clunk(rng, pm * 0.78), 0.500, pan=0.10, gain=0.46)
    _add_at(buf, _stone_bolt_clunk(rng, pm * 0.88), 0.635, pan=0.06, gain=0.19)

    # 7. Delicate glass prism tokens & bookmark fluttering onto gallery flagstones (0.85-1.28s)
    for k, ts in enumerate([0.88, 1.04, 1.19]):
        _add_at(buf, _glass_ping(1860.0 * pm * (0.92 + k * 0.11), 0.16, 22.0), ts, pan=-0.28 + k * 0.28, gain=0.075)
        _add_at(buf, _brass_detent_tick(rng, 0.82 + k * 0.08, 0.04), ts + 0.004, pan=-0.25 + k * 0.25, gain=0.08)

    buf = _add_gallery_reverb(buf, wet=0.30)
    # Soft fade-out last 100ms to exact zero
    fade_n = int(SR * 0.10)
    buf[-fade_n:, :] *= np.linspace(1.0, 0.0, fade_n)[:, None]

    # Normalize cleanly to peak -2.5 dBFS (matching rail_chest_open loudness!)
    peak = float(np.max(np.abs(buf)))
    if peak > 1e-6:
        buf *= (10 ** (-2.5 / 20.0)) / peak
    return buf


def write_wav_and_import(name: str, stereo: np.ndarray):
    SFX_DIR.mkdir(parents=True, exist_ok=True)
    wav_path = SFX_DIR / name
    pcm = np.clip(stereo * 32767.0, -32768, 32767).astype(np.int16)
    with wave.open(str(wav_path), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())

    rms_db = 20.0 * math.log10(max(1e-9, float(np.sqrt(np.mean(stereo ** 2)))))
    pk_db = 20.0 * math.log10(max(1e-9, float(np.max(np.abs(stereo)))))
    print(f"  {name:30s} {len(stereo)/SR:5.2f}s  peak={pk_db:5.1f} dBFS  rms={rms_db:5.1f} dBFS  {wav_path.stat().st_size} B")

    rel = wav_path.relative_to(ROOT).as_posix()
    imp_path = Path(str(wav_path) + ".import")
    if not imp_path.exists():
        h = hashlib.md5(rel.encode("utf-8")).hexdigest()
        imp_path.write_text(
            f"""[remap]

importer="wav"
type="AudioStreamWAV"
path="res://.godot/imported/{name}-{h}.sample"

[deps]

source_file="res://{rel}"
dest_files=["res://.godot/imported/{name}-{h}.sample"]

[params]

force/8_bit=false
force/mono=false
force/max_rate=false
force/max_rate_hz=44100
edit/trim=false
edit/normalize=false
edit/loop_mode=0
edit/loop_begin=0
edit/loop_end=-1
compress/mode=2
""",
            encoding="utf-8",
        )


def main():
    write_wav_and_import("corridor_chest_hover-01.wav", synth_hover(1))
    write_wav_and_import("corridor_chest_hover-02.wav", synth_hover(2))
    write_wav_and_import("corridor_chest_open-01.wav", synth_open(1))
    write_wav_and_import("corridor_chest_open-02.wav", synth_open(2))


if __name__ == "__main__":
    main()
