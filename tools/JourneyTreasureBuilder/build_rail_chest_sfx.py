#!/usr/bin/env python3
"""Deterministic physical-modeling SFX generator for the Act 3 Journey Railway Line
treasure chest (《海风黄铜行李箱》 / Coastal Railway Steamer Trunk).

Outputs (44.1 kHz stereo PCM16 WAV + Godot QOA one-shot .import):
  - sfx/journey/rail_chest_hover-01.wav / -02.wav  (~0.24s subtle tarnished-brass clasp tick + leather shift)
  - sfx/journey/rail_chest_open-01.wav  / -02.wav  (~1.65s twin buckle pop + leather strap snap + warm
                                                    steam-valve hiss + heavy wood-lid hinge flip & settle
                                                    + muted antique-brass treasure chime shimmer)
"""
from __future__ import annotations

import hashlib
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / "sfx" / "journey"
SR = 44_100


def biquad_bandpass(x: np.ndarray, freq_hz: float, q: float) -> np.ndarray:
    """Zero-dependency pure-NumPy FFT bandpass (exact frequency shaping, crisp stereo transients)."""
    n = len(x)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    bw = max(20.0, freq_hz / max(0.3, q))
    h = 1.0 / np.sqrt(1.0 + ((freqs - freq_hz) / (0.5 * bw)) ** 4)
    return np.fft.irfft(np.fft.rfft(x) * h, n=n)


def biquad_lowpass(x: np.ndarray, cutoff_hz: float, order: float = 3.0) -> np.ndarray:
    n = len(x)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    h = 1.0 / np.sqrt(1.0 + (freqs / max(20.0, cutoff_hz)) ** (2.0 * order))
    return np.fft.irfft(np.fft.rfft(x) * h, n=n)


def add_stereo(buf: np.ndarray, sig: np.ndarray, start_s: float, pan: float = 0.0, gain: float = 1.0) -> None:
    """Equal-power stereo placement into buf (shape [N, 2])."""
    i0 = int(round(start_s * SR))
    if i0 >= len(buf) or i0 + len(sig) <= 0:
        return
    src_a = max(0, -i0)
    dst_a = max(0, i0)
    count = min(len(sig) - src_a, len(buf) - dst_a)
    if count <= 0:
        return
    angle = (np.clip(pan, -1.0, 1.0) + 1.0) * (np.pi * 0.25)
    gl = float(np.cos(angle)) * gain
    gr = float(np.sin(angle)) * gain
    seg = sig[src_a : src_a + count]
    buf[dst_a : dst_a + count, 0] += seg * gl
    buf[dst_a : dst_a + count, 1] += seg * gr


def synth_brass_clasp(rng: np.random.Generator, pitch_mul: float = 1.0, dur_s: float = 0.14) -> np.ndarray:
    """Inharmonic damped brass spring-latch click + metallic ring."""
    n = int(round(dur_s * SR))
    t = np.arange(n, dtype=np.float64) / SR
    # Sharp contact transient burst
    burst = rng.standard_normal(n) * np.exp(-t / 0.0022)
    burst = biquad_bandpass(burst, 3400.0 * pitch_mul, 1.4) * 0.75
    # Antique brass modal partials
    modes = [
        (1180.0, 0.038, 0.35),
        (1940.0, 0.029, 0.50),
        (2875.0, 0.022, 0.42),
        (4310.0, 0.014, 0.32),
        (6120.0, 0.009, 0.18),
    ]
    ring = np.zeros(n, dtype=np.float64)
    for f0, tau, amp in modes:
        ph = rng.uniform(0.0, 2.0 * np.pi)
        ring += amp * np.sin(2.0 * np.pi * f0 * pitch_mul * t + ph) * np.exp(-t / tau)
    env = 1.0 - np.exp(-t / 0.0006)
    return (burst + ring * 0.65) * env


def synth_leather_snap(rng: np.random.Generator, pitch_mul: float = 1.0, dur_s: float = 0.16) -> np.ndarray:
    """Short warm mid-low leather strap whip & buckle release thwap."""
    n = int(round(dur_s * SR))
    t = np.arange(n, dtype=np.float64) / SR
    noise = rng.standard_normal(n)
    whoosh = biquad_bandpass(noise, 720.0 * pitch_mul, 1.1) * np.exp(-((t - 0.024) / 0.016) ** 2) * 0.6
    slap = biquad_bandpass(noise, 1450.0 * pitch_mul, 0.9) * np.exp(-t / 0.012) * 0.7
    thump_f = 240.0 * pitch_mul * np.exp(-t / 0.018) + 95.0
    thump = np.sin(2.0 * np.pi * np.cumsum(thump_f) / SR) * np.exp(-t / 0.024) * 0.55
    return whoosh + slap + thump


def synth_wood_thud(rng: np.random.Generator, f_base: float = 128.0, dur_s: float = 0.28) -> np.ndarray:
    """Hollow steamer-trunk cedar/leather box resonance thud."""
    n = int(round(dur_s * SR))
    t = np.arange(n, dtype=np.float64) / SR
    f_sweep = f_base * (1.0 + 0.55 * np.exp(-t / 0.014))
    body = np.sin(2.0 * np.pi * np.cumsum(f_sweep) / SR) * np.exp(-t / 0.068) * 0.85
    body += 0.42 * np.sin(2.0 * np.pi * (f_base * 1.68) * t) * np.exp(-t / 0.042)
    body += 0.22 * np.sin(2.0 * np.pi * (f_base * 2.54) * t) * np.exp(-t / 0.026)
    knock = biquad_bandpass(rng.standard_normal(n), 460.0, 1.5) * np.exp(-t / 0.011) * 0.55
    return (body + knock) * (1.0 - np.exp(-t / 0.0012))


def synth_steam_puff(rng: np.random.Generator, dur_s: float = 0.72) -> np.ndarray:
    """Gentle warm coastal-train steam release hiss (filtered soft pink-ish air)."""
    n = int(round(dur_s * SR))
    t = np.arange(n, dtype=np.float64) / SR
    white = rng.standard_normal(n)
    air_mid = biquad_bandpass(white, 2100.0, 0.75)
    air_hi = biquad_bandpass(white, 4800.0, 0.90) * 0.48
    air_lo = biquad_lowpass(white, 900.0, 2.0) * 0.35
    env = (1.0 - np.exp(-t / 0.022)) * np.exp(-t / 0.22)
    return (air_mid + air_hi + air_lo) * env


def synth_ticket_flutter(rng: np.random.Generator, dur_s: float = 0.28) -> np.ndarray:
    """Crisp cardstock train-ticket flutter brush."""
    n = int(round(dur_s * SR))
    t = np.arange(n, dtype=np.float64) / SR
    mod = 0.5 + 0.5 * np.sin(2.0 * np.pi * 24.0 * t + rng.uniform(0, 6.28))
    paper = biquad_bandpass(rng.standard_normal(n), 3100.0, 1.2)
    env = (1.0 - np.exp(-t / 0.018)) * np.exp(-t / 0.095) * (0.45 + 0.55 * mod)
    return paper * env


def synth_brass_chime(rng: np.random.Generator, variant_shift: float = 1.0, dur_s: float = 1.25) -> np.ndarray:
    """Warm, restrained station-bell / antique brass discovery arpeggio (Dmaj9 shimmer)."""
    n = int(round(dur_s * SR))
    buf = np.zeros((n, 2), dtype=np.float64)
    # D5, F#5, A5, E6 — matches warm D-major key of Journey rest-site acoustic track!
    notes = [
        (587.33, 0.000, -0.22, 0.24, 0.58),
        (739.99, 0.048, +0.20, 0.21, 0.55),
        (880.00, 0.098, -0.10, 0.20, 0.62),
        (1318.51, 0.155, +0.16, 0.13, 0.52),
    ]
    for freq, delay, pan, amp, tau in notes:
        ln = int(round(0.98 * SR))
        t = np.arange(ln, dtype=np.float64) / SR
        f = freq * variant_shift
        tone = (
            1.00 * np.sin(2.0 * np.pi * f * t) * np.exp(-t / tau)
            + 0.34 * np.sin(2.0 * np.pi * f * 2.003 * t + 0.3) * np.exp(-t / (tau * 0.48))
            + 0.14 * np.sin(2.0 * np.pi * f * 2.996 * t + 1.1) * np.exp(-t / (tau * 0.24))
        )
        tone *= 1.0 - np.exp(-t / 0.004)
        add_stereo(buf, tone, delay, pan=pan, gain=amp)
    return buf


def simple_hall_tail(buf: np.ndarray, wet: float = 0.18) -> np.ndarray:
    """Short warm wooden-platform early reflections (zero external deps)."""
    out = buf.copy()
    taps = [
        (0.017, 0.36, 0, 1),
        (0.029, 0.28, 1, 0),
        (0.047, 0.22, 0, 0),
        (0.071, 0.16, 1, 1),
        (0.103, 0.11, 0, 1),
        (0.149, 0.07, 1, 0),
    ]
    tail = np.zeros_like(buf)
    for delay_s, g, sc, dc in taps:
        d = int(round(delay_s * SR))
        if d < len(buf):
            tail[d:, dc] += buf[:-d, sc] * g
    tail[:, 0] = biquad_lowpass(tail[:, 0], 4200.0, 2.0)
    tail[:, 1] = biquad_lowpass(tail[:, 1], 4200.0, 2.0)
    return out + tail * wet


def write_wav_and_import(path: Path, stereo: np.ndarray, target_peak_db: float, uid_tag: str) -> None:
    x = stereo - np.mean(stereo, axis=0, keepdims=True)
    # 2ms fade-in, 25ms fade-out for zero clicks
    fi = min(len(x), int(0.002 * SR))
    fo = min(len(x), int(0.025 * SR))
    x[:fi] *= np.linspace(0.0, 1.0, fi)[:, None]
    x[-fo:] *= (0.5 + 0.5 * np.cos(np.linspace(0.0, np.pi, fo)))[:, None]

    pk = float(np.max(np.abs(x)))
    if pk > 1e-9:
        x *= (10.0 ** (target_peak_db / 20.0)) / pk
    pcm16 = np.round(np.clip(x, -1.0, 1.0) * 32767.0).astype("<i2")
    pcm16[0, :] = 0
    pcm16[-1, :] = 0

    with wave.open(str(path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm16.tobytes())

    rel_res = "res://" + path.relative_to(ROOT).as_posix()
    md5_hex = hashlib.md5(rel_res.encode("utf-8")).hexdigest()
    uid_seed = hashlib.sha1(rel_res.encode("utf-8")).hexdigest()[:10]
    sample_dest = f"res://.godot/imported/{path.name}-{md5_hex}.sample"
    imp = f"""[remap]

importer="wav"
type="AudioStreamWAV"
uid="uid://{uid_tag}{uid_seed}"
path="{sample_dest}"

[deps]

source_file="{rel_res}"
dest_files=["{sample_dest}"]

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
"""
    path.with_name(path.name + ".import").write_text(imp, encoding="utf-8", newline="\n")
    rms_db = 20.0 * np.log10(float(np.sqrt(np.mean(x ** 2))) + 1e-12)
    print(f"  wrote {path.name}: {len(pcm16)/SR:.2f}s peak={target_peak_db:.1f}dBFS rms={rms_db:.1f}dBFS")


def main() -> int:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    for idx in (1, 2):
        rng = np.random.default_rng(7700 + idx * 131)
        pm = 1.0 if idx == 1 else 1.045

        # Hover: delicate brass clasp tick + faint leather creak shift
        hov = np.zeros((int(round(0.24 * SR)), 2), dtype=np.float64)
        add_stereo(hov, synth_brass_clasp(rng, pitch_mul=1.18 * pm, dur_s=0.11), 0.008, pan=0.05 if idx == 1 else -0.06, gain=0.65)
        add_stereo(hov, synth_leather_snap(rng, pitch_mul=1.35 * pm, dur_s=0.09), 0.004, pan=-0.12, gain=0.18)
        hov = simple_hall_tail(hov, wet=0.12)
        write_wav_and_import(OUT_DIR / f"rail_chest_hover-0{idx}.wav", hov, -10.5, f"jrch{idx}")

        # Open: twin buckle pop -> center latch -> leather straps whip -> steam hiss + wood lid swing -> hinge stop thud + ticket flutter + warm brass chime
        opn = np.zeros((int(round(1.65 * SR)), 2), dtype=np.float64)
        add_stereo(opn, synth_brass_clasp(rng, pitch_mul=0.96 * pm, dur_s=0.13), 0.006, pan=-0.34, gain=0.78)
        add_stereo(opn, synth_brass_clasp(rng, pitch_mul=1.06 * pm, dur_s=0.13), 0.068, pan=+0.30, gain=0.82)
        add_stereo(opn, synth_leather_snap(rng, pitch_mul=0.95 * pm, dur_s=0.14), 0.055, pan=-0.38, gain=0.48)
        add_stereo(opn, synth_leather_snap(rng, pitch_mul=1.05 * pm, dur_s=0.14), 0.105, pan=+0.36, gain=0.50)
        # Main central clasp pop + lid launch
        add_stereo(opn, synth_brass_clasp(rng, pitch_mul=0.82 * pm, dur_s=0.18), 0.145, pan=0.0, gain=0.95)
        add_stereo(opn, synth_wood_thud(rng, f_base=118.0 * pm, dur_s=0.26), 0.155, pan=0.0, gain=0.72)
        # Soft antique train steam puff as golden light bursts out
        add_stereo(opn, synth_steam_puff(rng, dur_s=0.72), 0.175, pan=-0.08, gain=0.26)
        # Fluttering punched train tickets
        add_stereo(opn, synth_ticket_flutter(rng, dur_s=0.26), 0.240, pan=-0.26, gain=0.22)
        add_stereo(opn, synth_ticket_flutter(rng, dur_s=0.28), 0.310, pan=+0.28, gain=0.20)
        # Heavy barrel-lid stops against back hinge & settles
        add_stereo(opn, synth_wood_thud(rng, f_base=96.0 * pm, dur_s=0.30), 0.390, pan=0.08, gain=0.68)
        add_stereo(opn, synth_wood_thud(rng, f_base=110.0 * pm, dur_s=0.18), 0.515, pan=0.05, gain=0.26)
        # Warm brass treasure chime blooming inside the golden cone
        chime = synth_brass_chime(rng, variant_shift=1.0 if idx == 1 else 1.0, dur_s=1.25)
        c0 = int(round(0.21 * SR))
        ln = min(len(chime), len(opn) - c0)
        opn[c0 : c0 + ln] += chime[:ln] * 0.58
        opn = simple_hall_tail(opn, wet=0.22)
        write_wav_and_import(OUT_DIR / f"rail_chest_open-0{idx}.wav", opn, -2.5, f"jrco{idx}")

    print("RAIL_CHEST_SFX_READY")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
