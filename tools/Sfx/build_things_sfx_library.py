#!/usr/bin/env python3
"""
Hybrid Sound-Skill SFX Builder for STS2_Things.

Combines:
  1. sfx-sources   : Curated CC0 real-world foley recordings (48 kHz stereo slices)
  2. procedural-audio : Custom DSP synthesis (modal/subtractive/FM/granular) + pedalboard studio FX
  3. audio-mixing  : STS2 vanilla-calibrated RMS/Peak/Warmth mastering (48 kHz PCM16 stereo WAV)

Outputs all custom SFX under STS2_Things/sfx/{abyssal_inkmaw,minigames,bosses,monsters,vfx,events}/
and generates deterministic Godot 4.5.1 QOA .wav.import sidecars if missing.
"""

from __future__ import annotations

import hashlib
import json
import math
import os
import wave
from pathlib import Path
from typing import Callable

import numpy as np
import soundfile as sf
from scipy import signal
from pedalboard import (
    Chorus,
    Compressor,
    Delay,
    Distortion,
    HighpassFilter,
    Limiter,
    LowpassFilter,
    PeakFilter,
    Pedalboard,
    Reverb,
)

ROOT = Path(__file__).resolve().parents[2]
SFX_ROOT = ROOT / "sfx"
SR = 48_000

DEFAULT_FOLEY_DIR = Path(
    os.environ.get(
        "STS2_FOLEY_DIR",
        r"C:\Users\adner\.gemini\antigravity\brain\13a44994-fcd1-43a7-9bd6-e914c417b74e\scratch\cc0_foley\decoded_48k",
    )
)

_FOLEY_CACHE: dict[str, np.ndarray] = {}


# ---------------------------------------------------------------------------
# Core DSP & Mixing Utilities
# ---------------------------------------------------------------------------

def to_stereo(x: np.ndarray) -> np.ndarray:
    arr = np.asarray(x, dtype=np.float32)
    if arr.ndim == 1:
        return np.column_stack((arr, arr))
    if arr.shape[1] == 1:
        return np.column_stack((arr[:, 0], arr[:, 0]))
    return arr[:, :2].copy()


def rms_val(x: np.ndarray) -> float:
    return float(np.sqrt(np.mean(np.square(x, dtype=np.float64))))


def dbfs(val: float) -> float:
    return -120.0 if val <= 1e-12 else 20.0 * math.log10(val)


def pad_or_trim(x: np.ndarray, length: int) -> np.ndarray:
    st = to_stereo(x)
    if len(st) >= length:
        return st[:length].copy()
    out = np.zeros((length, 2), dtype=np.float32)
    out[: len(st)] = st
    return out


def place(canvas: np.ndarray, clip: np.ndarray, offset_s: float, gain: float = 1.0, pan: float = 0.0) -> None:
    st = to_stereo(clip) * float(gain)
    if abs(pan) > 1e-4:
        angle = (np.clip(pan, -1.0, 1.0) + 1.0) * math.pi * 0.25
        st[:, 0] *= math.cos(angle) * math.sqrt(2.0)
        st[:, 1] *= math.sin(angle) * math.sqrt(2.0)
    start = int(round(offset_s * SR))
    if start >= len(canvas) or start + len(st) <= 0:
        return
    src_s = max(0, -start)
    dst_s = max(0, start)
    n = min(len(st) - src_s, len(canvas) - dst_s)
    if n > 0:
        canvas[dst_s : dst_s + n] += st[src_s : src_s + n]


def fade_edges(x: np.ndarray, fade_in_s: float = 0.004, fade_out_s: float = 0.025) -> np.ndarray:
    st = to_stereo(x)
    n = len(st)
    fi = min(n // 2, max(1, int(round(fade_in_s * SR))))
    fo = min(n // 2, max(1, int(round(fade_out_s * SR))))
    if fi > 1:
        ramp = 0.5 - 0.5 * np.cos(np.linspace(0.0, math.pi, fi, dtype=np.float32))
        st[:fi] *= ramp[:, None]
    if fo > 1:
        ramp = 0.5 + 0.5 * np.cos(np.linspace(0.0, math.pi, fo, dtype=np.float32))
        st[-fo:] *= ramp[:, None]
    return st


def pitch_shift_resample(x: np.ndarray, semitones: float) -> np.ndarray:
    st = to_stereo(x)
    if abs(semitones) < 1e-4 or len(st) < 8:
        return st
    rate = 2.0 ** (semitones / 12.0)
    new_len = max(8, int(round(len(st) / rate)))
    old_idx = np.linspace(0.0, len(st) - 1, new_len, dtype=np.float64)
    l = np.interp(old_idx, np.arange(len(st)), st[:, 0]).astype(np.float32)
    r = np.interp(old_idx, np.arange(len(st)), st[:, 1]).astype(np.float32)
    return np.column_stack((l, r))


def load_foley(prefix: str, start_s: float, dur_s: float, semitones: float = 0.0,
               fade_in_s: float = 0.006, fade_out_s: float = 0.04) -> np.ndarray | None:
    if not DEFAULT_FOLEY_DIR.is_dir():
        return None
    if prefix not in _FOLEY_CACHE:
        matches = sorted(DEFAULT_FOLEY_DIR.glob(f"{prefix}*.wav"))
        if not matches:
            return None
        data, sr = sf.read(str(matches[0]), dtype="float32")
        if sr != SR:
            new_len = int(round(len(data) * SR / sr))
            data = signal.resample(data, new_len).astype(np.float32)
        _FOLEY_CACHE[prefix] = to_stereo(data)
    src = _FOLEY_CACHE[prefix]
    s0 = max(0, int(round(start_s * SR)))
    n = max(16, int(round(dur_s * SR)))
    seg = src[s0 : min(len(src), s0 + n)].copy()
    if len(seg) < 16:
        return None
    if abs(semitones) > 1e-4:
        seg = pitch_shift_resample(seg, semitones)
    r = rms_val(seg)
    if r > 1e-7:
        seg = seg / r * 0.25
    return fade_edges(seg, fade_in_s, fade_out_s)


def run_board(x: np.ndarray, board: Pedalboard) -> np.ndarray:
    st = to_stereo(x)
    # pedalboard expects (channels, samples) float32
    processed = board(st.T.copy(), SR)
    return processed.T.astype(np.float32)


def biquad_filter(x: np.ndarray, ftype: str, cutoff: float | tuple[float, float], order: int = 2) -> np.ndarray:
    st = to_stereo(x)
    nyq = SR * 0.5
    if isinstance(cutoff, tuple):
        wn = (max(20.0, cutoff[0]) / nyq, min(nyq * 0.95, cutoff[1]) / nyq)
    else:
        wn = max(20.0, min(nyq * 0.95, cutoff)) / nyq
    sos = signal.butter(order, wn, btype=ftype, output="sos")
    return signal.sosfilt(sos, st, axis=0).astype(np.float32)


def pink_noise(length: int, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    white = rng.normal(0.0, 1.0, length).astype(np.float32)
    spec = np.fft.rfft(white)
    freqs = np.fft.rfftfreq(length, 1.0 / SR)
    spec /= np.sqrt(np.maximum(freqs, 20.0))
    spec[0] = 0.0
    out = np.fft.irfft(spec, n=length).astype(np.float32)
    r = rms_val(out)
    return out / r if r > 1e-9 else out


def band_noise(length: int, center_hz: float, oct_width: float, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    white = rng.normal(0.0, 1.0, length).astype(np.float32)
    spec = np.fft.rfft(white)
    freqs = np.fft.rfftfreq(length, 1.0 / SR)
    ratio = np.maximum(freqs, 1.0) / max(20.0, center_hz)
    weights = np.exp(-0.5 * (np.log2(ratio) / max(0.08, oct_width)) ** 2)
    weights[0] = 0.0
    out = np.fft.irfft(spec * weights, n=length).astype(np.float32)
    r = rms_val(out)
    return out / r if r > 1e-9 else out


def stereo_widen(mono: np.ndarray, seed: int, width: float = 0.22, delay_ms: float = 6.0) -> np.ndarray:
    d = max(1, int(round(delay_ms * 0.001 * SR)))
    side = np.roll(mono, d)
    side[:d] = 0.0
    rng = np.random.default_rng(seed)
    micro = rng.uniform(0.95, 1.05)
    l = mono + side * width
    r = mono * micro - side * width * 0.9
    return np.column_stack((l, r)).astype(np.float32)


def exp_sweep(dur_s: float, f0: float, f1: float, phase0: float = 0.0) -> np.ndarray:
    n = max(16, int(round(dur_s * SR)))
    t = np.linspace(0.0, 1.0, n, dtype=np.float64)
    freqs = f0 * ((f1 / max(1.0, f0)) ** t)
    phase = phase0 + 2.0 * math.pi * np.cumsum(freqs) / SR
    return np.sin(phase).astype(np.float32)


def modal_hit(dur_s: float, base_hz: float, ratios: list[float], decays: list[float],
              amps: list[float], seed: int, pitch_drop: float = 0.0) -> np.ndarray:
    n = max(16, int(round(dur_s * SR)))
    t = np.arange(n, dtype=np.float64) / SR
    rng = np.random.default_rng(seed)
    out = np.zeros(n, dtype=np.float64)
    for r, d, a in zip(ratios, decays, amps):
        f = base_hz * r * rng.uniform(0.992, 1.008)
        if pitch_drop != 0.0:
            freq_curve = f * (1.0 + pitch_drop * np.exp(-t * 28.0))
            ph = 2.0 * math.pi * np.cumsum(freq_curve) / SR + rng.uniform(0, 2 * math.pi)
        else:
            ph = 2.0 * math.pi * f * t + rng.uniform(0, 2 * math.pi)
        out += a * np.sin(ph) * np.exp(-t / max(0.004, d))
    # Subtle mallet attack click
    atk = min(n, int(0.004 * SR))
    out[:atk] *= np.linspace(0.0, 1.0, atk)
    return out.astype(np.float32)


def bubble_cluster(dur_s: float, count: int, f_range: tuple[float, float], seed: int, lp_hz: float = 1100.0) -> np.ndarray:
    n = max(16, int(round(dur_s * SR)))
    out = np.zeros((n, 2), dtype=np.float32)
    rng = np.random.default_rng(seed)
    for _ in range(count):
        t0 = rng.uniform(0.0, max(0.02, dur_s - 0.08))
        bdur = rng.uniform(0.026, 0.062)
        f0 = rng.uniform(*f_range)
        f1 = f0 * rng.uniform(1.38, 1.85)
        b = exp_sweep(bdur, f0, f1)
        m = len(b)
        env = np.maximum(0.0, np.sin(np.linspace(0.0, math.pi, m, dtype=np.float32))) ** 1.6
        pan = rng.uniform(-0.55, 0.55)
        place(out, b * env, t0, gain=rng.uniform(0.35, 0.85), pan=pan)
    return biquad_filter(out, "lowpass", lp_hz)


def master_sts2(
    audio: np.ndarray,
    target_rms_dbfs: float,
    peak_dbfs: float = -8.0,
    warm_lp_hz: float = 9200.0,
    hp_hz: float = 32.0,
    reverb_wet: float = 0.0,
    reverb_room: float = 0.35,
    fade_in_s: float = 0.003,
    fade_out_s: float = 0.035,
) -> np.ndarray:
    st = to_stereo(np.nan_to_num(audio))
    # Remove DC
    st -= np.mean(st, axis=0, keepdims=True)
    # Build studio finishing chain via pedalboard
    plugins = [
        HighpassFilter(cutoff_frequency_hz=hp_hz),
        LowpassFilter(cutoff_frequency_hz=warm_lp_hz),
    ]
    if reverb_wet > 0.001:
        plugins.append(Reverb(room_size=reverb_room, damping=0.68, wet_level=reverb_wet, dry_level=1.0 - reverb_wet * 0.35, width=0.85))
    st = run_board(st, Pedalboard(plugins))
    st = fade_edges(st, fade_in_s, fade_out_s)
    st -= np.mean(st, axis=0, keepdims=True)

    # Calibrate active RMS (ignore leading/trailing silence < -50 dB) so short bursts aren't over-boosted
    mono = st.mean(axis=1)
    peak_raw = float(np.max(np.abs(st)))
    if peak_raw <= 1e-8:
        return st
    active_mask = np.abs(mono) > peak_raw * 0.03
    if np.count_nonzero(active_mask) > int(0.015 * SR):
        cur_rms = rms_val(st[active_mask])
    else:
        cur_rms = rms_val(st)
    # Blend full-clip RMS with active RMS for STS2 compatibility
    full_rms = rms_val(st)
    eff_rms = 0.65 * full_rms + 0.35 * cur_rms
    if eff_rms > 1e-9:
        st = st * (10.0 ** (target_rms_dbfs / 20.0) / eff_rms)

    # Soft-knee limiter at peak_dbfs so crest remains musical and never clips
    ceiling = 10.0 ** (peak_dbfs / 20.0)
    pk = float(np.max(np.abs(st)))
    if pk > ceiling:
        # Soft saturation only on overs > 0.85*ceiling, then exact scale
        st = np.tanh(st / (ceiling * 1.18)) * (ceiling * 1.18)
        pk2 = float(np.max(np.abs(st)))
        if pk2 > ceiling:
            st *= ceiling / pk2
    return fade_edges(st, fade_in_s, fade_out_s)


def write_wav_and_import(rel_path: str, audio: np.ndarray) -> dict[str, float]:
    out_path = SFX_ROOT / rel_path
    out_path.parent.mkdir(parents=True, exist_ok=True)
    pcm = np.round(np.clip(audio, -1.0, 1.0) * 32767.0).astype("<i2")
    with wave.open(str(out_path), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())

    # Create Godot .wav.import sidecar if missing (matches gravetide_slug compress/mode=2 QOA)
    imp_path = Path(str(out_path) + ".import")
    if not imp_path.exists():
        res_src = f"res://sfx/{rel_path.replace(os.sep, '/')}"
        md5 = hashlib.md5(res_src.encode("utf-8")).hexdigest()
        uid_hash = hashlib.sha256(res_src.encode("utf-8")).hexdigest()[:12]
        sample_dst = f"res://.godot/imported/{out_path.name}-{md5}.sample"
        imp_text = (
            "[remap]\n\n"
            'importer="wav"\n'
            'type="AudioStreamWAV"\n'
            f'uid="uid://th{uid_hash}"\n'
            f'path="{sample_dst}"\n\n'
            "[deps]\n\n"
            f'source_file="{res_src}"\n'
            f'dest_files=["{sample_dst}"]\n\n'
            "[params]\n\n"
            "force/8_bit=false\n"
            "force/mono=false\n"
            "force/max_rate=false\n"
            "force/max_rate_hz=44100\n"
            "edit/trim=false\n"
            "edit/normalize=false\n"
            "edit/loop_mode=0\n"
            "edit/loop_begin=0\n"
            "edit/loop_end=-1\n"
            "compress/mode=2\n"
        )
        imp_path.write_text(imp_text, encoding="utf-8")

    return {
        "dur": round(len(audio) / SR, 3),
        "rms_db": round(dbfs(rms_val(audio)), 2),
        "peak_db": round(dbfs(float(np.max(np.abs(audio)))), 2),
    }


# ---------------------------------------------------------------------------
# Group 1: Abyssal Inkmaw Boss + Tentacles + Ink Spray / Wash
# ---------------------------------------------------------------------------

def make_inkmaw_tidal_crash(v: int) -> np.ndarray:
    dur = 1.48
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR
    semi = -1.5 + v * 1.4

    # Sub-oceanic drop slam
    sub = exp_sweep(0.85, 118.0 * (1 + v * 0.04), 34.0) * np.exp(-np.arange(int(0.85 * SR)) / SR * 3.4)
    place(c, sub, 0.04, gain=1.05)

    # Real ocean wave crash + heavy water splash foley
    surf = load_foley("fs_789510", 10.6 + v * 9.8, 1.35, semitones=semi - 2.0)
    if surf is not None:
        place(c, biquad_filter(surf, "lowpass", 4200.0), 0.02, gain=0.95)
    splash = load_foley("fs_737644", 10.65 if v == 1 else 7.65, 1.15, semitones=semi - 3.0)
    if splash is not None:
        place(c, splash, 0.03, gain=0.88)
    punch = load_foley("fs_399183", 0.02, 0.70, semitones=semi - 4.0)
    if punch is not None:
        place(c, biquad_filter(punch, "lowpass", 1600.0), 0.02, gain=0.72)

    # Procedural brine spray tail
    spray = band_noise(n, 1400.0, 1.1, 100 + v) * (t / 0.12).clip(0, 1) * np.exp(-t * 2.5)
    place(c, stereo_widen(spray, 110 + v, 0.35), 0.0, gain=0.22)
    return master_sts2(c, -28.8, -7.5, warm_lp_hz=7600.0, reverb_wet=0.22, reverb_room=0.55)


def make_inkmaw_undertow_slash(v: int) -> np.ndarray:
    dur = 0.68
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR
    semi = -1.0 + v * 1.6

    # Whip crack + wet splash
    whip = load_foley("fs_615761" if v == 1 else "fs_529925", 0.02, 0.45, semitones=semi - 3.0)
    if whip is not None:
        place(c, biquad_filter(whip, "bandpass", (280.0, 5400.0)), 0.01, gain=0.92)
    splash = load_foley("fs_50623", 11.9 if v == 1 else 1.6, 0.55, semitones=semi - 1.5)
    if splash is not None:
        place(c, splash, 0.04, gain=0.85)
    # Brine cut sweep
    cut = exp_sweep(0.28, 340.0, 72.0) * np.exp(-np.arange(int(0.28 * SR)) / SR * 8.5)
    place(c, cut, 0.01, gain=0.75)
    whoosh = band_noise(n, 1850.0, 0.9, 120 + v) * np.sin(np.minimum(1.0, t / 0.14) * math.pi * 0.5) * np.exp(-t * 5.2)
    place(c, stereo_widen(whoosh, 125 + v, 0.3), 0.0, gain=0.25)
    return master_sts2(c, -30.2, -8.5, warm_lp_hz=8200.0, reverb_wet=0.14, reverb_room=0.38)


def make_inkmaw_pressure_pulse(v: int) -> np.ndarray:
    dur = 1.22
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR

    # Deep abyssal submarine pressure groan + sub swell
    f0 = 56.0 + v * 4.0
    env = (1.0 - np.exp(-t * 6.5)) * np.exp(-np.maximum(0.0, t - 0.32) * 2.8)
    drone = (
        0.65 * np.sin(2 * math.pi * f0 * t + 0.4 * np.sin(2 * math.pi * 3.2 * t))
        + 0.35 * np.sin(2 * math.pi * f0 * 1.498 * t)
        + 0.20 * np.sin(2 * math.pi * f0 * 2.02 * t)
    ) * env
    place(c, stereo_widen(drone.astype(np.float32), 130 + v, 0.28, 9.0), 0.0, gain=0.95)

    # Underwater bubbles + dark squelch
    place(c, bubble_cluster(0.95, 11, (110.0, 320.0), 140 + v), 0.08, gain=0.28)
    surf = load_foley("fs_789510", 4.5 + v * 3.0, 1.0, semitones=-8.0)
    if surf is not None:
        place(c, biquad_filter(surf, "lowpass", 650.0), 0.0, gain=0.55)
    c = run_board(c, Pedalboard([Chorus(rate_hz=0.8, depth=0.35, mix=0.35)]))
    return master_sts2(c, -31.8, -10.5, warm_lp_hz=3600.0, reverb_wet=0.28, reverb_room=0.68)


def make_inkmaw_summon_emerge(v: int) -> np.ndarray:
    dur = 1.25
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -1.2 + v * 1.5

    # Stone bridge crack + water surge + wet fleshy rise
    rock = load_foley("fs_512243", 0.32 if v == 1 else 2.55, 0.85, semitones=semi - 2.5)
    if rock is not None:
        place(c, biquad_filter(rock, "lowpass", 4200.0), 0.02, gain=0.85)
    splash = load_foley("fs_737644", 2.65 if v == 1 else 5.0, 0.95, semitones=semi - 2.0)
    if splash is not None:
        place(c, splash, 0.14, gain=0.82)
    squish = load_foley("fs_216882", 63.3 if v == 1 else 46.6, 0.85, semitones=semi - 4.0)
    if squish is not None:
        place(c, biquad_filter(squish, "bandpass", (160.0, 2200.0)), 0.18, gain=0.65)
    rise = exp_sweep(0.65, 48.0, 132.0) * np.sin(np.linspace(0, math.pi, int(0.65 * SR))) ** 1.3
    place(c, rise, 0.05, gain=0.70)
    return master_sts2(c, -29.8, -8.5, warm_lp_hz=6800.0, reverb_wet=0.20, reverb_room=0.5)


def make_inkmaw_ink_charge(_: int) -> np.ndarray:
    dur = 1.15
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR

    # Rising dark abyssal suction inhale + real deep water boil + sub-bass swell
    inhale = exp_sweep(1.05, 38.0, 148.0) * (t[: int(1.05 * SR)] / 1.05) ** 1.7
    place(c, stereo_widen(inhale, 151, 0.25), 0.02, gain=0.92)
    hiss = band_noise(n, 580.0, 1.05, 152) * ((t / dur) ** 1.8) * np.exp(-np.maximum(0.0, t - 0.96) * 18.0)
    place(c, stereo_widen(hiss, 153, 0.35), 0.0, gain=0.58)
    surf = load_foley("fs_789510", 4.8, 1.05, semitones=-6.0)
    if surf is not None:
        env = np.linspace(0.20, 1.0, len(surf), dtype=np.float32)[:, None]
        place(c, biquad_filter(surf, "lowpass", 1800.0) * env, 0.02, gain=0.78)
    bub = load_foley("fs_539823", 1.4, 1.0, semitones=-6.5)
    if bub is not None:
        place(c, biquad_filter(bub, "lowpass", 1400.0) * np.linspace(0.2, 0.9, len(bub), dtype=np.float32)[:, None], 0.06, gain=0.55)
    return master_sts2(c, -31.2, -10.2, warm_lp_hz=4400.0, reverb_wet=0.24, reverb_room=0.60)


def make_inkmaw_ink_spray(_: int) -> np.ndarray:
    dur = 1.95
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR

    # Pressurized hydro-ink cannon blast + ocean roar + viscous splatter drench
    blast_sub = exp_sweep(1.2, 165.0, 38.0) * np.exp(-np.arange(int(1.2 * SR)) / SR * 1.9)
    place(c, blast_sub, 0.02, gain=0.95)
    jet_env = (1.0 - np.exp(-t * 22.0)) * np.exp(-np.maximum(0.0, t - 0.75) * 2.4)
    jet = (band_noise(n, 920.0, 1.25, 161) * 0.7 + band_noise(n, 2600.0, 0.85, 162) * 0.35) * jet_env
    place(c, stereo_widen(jet.astype(np.float32), 163, 0.42, 8.0), 0.0, gain=0.70)

    surf = load_foley("fs_789510", 10.8, 1.75, semitones=-2.5)
    if surf is not None:
        place(c, surf, 0.02, gain=0.92)
    steam = load_foley("fs_234782", 0.15, 1.25, semitones=-6.0)
    if steam is not None:
        place(c, biquad_filter(steam, "bandpass", (320.0, 4200.0)), 0.04, gain=0.72)
    splash = load_foley("fs_737644", 10.7, 1.15, semitones=-3.5)
    if splash is not None:
        place(c, splash, 0.45, gain=0.78)
    place(c, bubble_cluster(1.4, 22, (120.0, 440.0), 164), 0.35, gain=0.35)
    c = run_board(c, Pedalboard([Distortion(drive_db=4.0), Compressor(threshold_db=-16, ratio=3.0)]))
    return master_sts2(c, -28.5, -7.2, warm_lp_hz=7200.0, reverb_wet=0.22, reverb_room=0.60)


def make_inkmaw_phase2_roar(_: int) -> np.ndarray:
    dur = 2.05
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR

    # Colossal abyssal leviathan brass-like organic roar + crashing tide + stone crack
    roar_env = (1.0 - np.exp(-t * 5.0)) * np.exp(-np.maximum(0.0, t - 0.72) * 1.9)
    f_curve = 98.0 * np.exp(-t * 0.48) + 46.0
    ph = 2.0 * math.pi * np.cumsum(f_curve) / SR
    vibrato = 0.25 * np.sin(2 * math.pi * 6.5 * t)
    roar = (
        0.70 * np.sin(ph + vibrato)
        + 0.45 * np.sin(ph * 1.505 + vibrato * 1.2)
        + 0.30 * np.tanh(2.2 * np.sin(ph * 2.01))
        + 0.20 * np.sin(ph * 2.98)
    ) * roar_env
    place(c, stereo_widen(roar.astype(np.float32), 171, 0.35, 10.0), 0.0, gain=0.95)

    surf = load_foley("fs_789510", 20.5, 1.9, semitones=-4.0)
    if surf is not None:
        place(c, surf, 0.02, gain=0.82)
    rock = load_foley("fs_512243", 4.1, 1.3, semitones=-5.0)
    if rock is not None:
        place(c, biquad_filter(rock, "lowpass", 3400.0), 0.08, gain=0.68)
    c = run_board(c, Pedalboard([Distortion(drive_db=5.5), Chorus(rate_hz=1.2, depth=0.35, mix=0.3)]))
    return master_sts2(c, -28.5, -7.0, warm_lp_hz=6400.0, reverb_wet=0.28, reverb_room=0.72)


def make_inkmaw_tentacle_slam(v: int) -> np.ndarray:
    dur = 0.92
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -1.8 + v * 1.7

    sub = exp_sweep(0.48, 128.0, 38.0) * np.exp(-np.arange(int(0.48 * SR)) / SR * 5.8)
    place(c, sub, 0.01, gain=1.0)
    punch = load_foley("fs_399183", 0.02, 0.65, semitones=semi - 2.5)
    if punch is not None:
        place(c, punch, 0.01, gain=0.92)
    splash = load_foley("fs_737644", 7.75 if v == 1 else 2.7, 0.72, semitones=semi - 1.5)
    if splash is not None:
        place(c, biquad_filter(splash, "lowpass", 5200.0), 0.02, gain=0.70)
    squish = load_foley("fs_216882", 21.1 if v == 1 else 17.1, 0.50, semitones=semi - 2.0)
    if squish is not None:
        place(c, squish, 0.03, gain=0.48)
    return master_sts2(c, -29.2, -7.8, warm_lp_hz=7200.0, reverb_wet=0.16, reverb_room=0.45)


def make_inkmaw_tentacle_whip(v: int) -> np.ndarray:
    dur = 0.56
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -1.6 + v * 1.4

    src = "fs_529925" if v % 2 == 1 else "fs_615761"
    whip = load_foley(src, 0.01, 0.48, semitones=semi - 1.5)
    if whip is not None:
        place(c, whip, 0.01, gain=0.95)
    splash = load_foley("fs_50623", (1.6, 5.4, 7.15)[v - 1], 0.42, semitones=semi)
    if splash is not None:
        place(c, biquad_filter(splash, "highpass", 420.0), 0.03, gain=0.62)
    snap = exp_sweep(0.16, 480.0, 95.0) * np.exp(-np.arange(int(0.16 * SR)) / SR * 14.0)
    place(c, snap, 0.02, gain=0.58)
    return master_sts2(c, -30.5, -8.5, warm_lp_hz=8600.0, reverb_wet=0.12, reverb_room=0.35)


def make_inkmaw_tentacle_coil(v: int) -> np.ndarray:
    dur = 0.84
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -1.0 + v * 1.5

    squish = load_foley("fs_216882", 63.4 if v == 1 else 46.7, 0.72, semitones=semi - 4.0)
    if squish is not None:
        place(c, biquad_filter(squish, "bandpass", (140.0, 2200.0)), 0.02, gain=0.92)
    stone = load_foley("fs_743246", 0.0, 0.24, semitones=semi - 6.0)
    if stone is not None:
        place(c, stone, 0.12, gain=0.68)
    hum = exp_sweep(0.70, 78.0, 126.0) * np.maximum(0.0, np.sin(np.linspace(0, math.pi, int(0.70 * SR)))) ** 1.3
    place(c, stereo_widen(hum, 180 + v, 0.28), 0.04, gain=0.72)
    splash = load_foley("fs_50623", 5.45 if v == 1 else 7.2, 0.50, semitones=semi - 5.0)
    if splash is not None:
        place(c, biquad_filter(splash, "lowpass", 2200.0), 0.06, gain=0.52)
    return master_sts2(c, -31.8, -10.2, warm_lp_hz=4800.0, reverb_wet=0.18, reverb_room=0.45)


def make_inkmaw_tentacle_sever(v: int) -> np.ndarray:
    dur = 1.05
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -1.2 + v * 1.6

    # Wet tear snap + plunging splash + low monster recoil groan
    crack = load_foley("fs_719973", 0.01, 0.55, semitones=semi - 5.0)
    if crack is not None:
        place(c, biquad_filter(crack, "lowpass", 4200.0), 0.01, gain=0.82)
    squish = load_foley("fs_216882", 21.05 if v == 1 else 63.4, 0.85, semitones=semi - 2.0)
    if squish is not None:
        place(c, squish, 0.04, gain=0.85)
    splash = load_foley("fs_737644", 5.0 if v == 1 else 10.75, 0.80, semitones=semi - 1.0)
    if splash is not None:
        place(c, splash, 0.16, gain=0.65)
    groan = exp_sweep(0.85, 168.0, 62.0) * np.exp(-np.arange(int(0.85 * SR)) / SR * 3.0)
    place(c, stereo_widen(groan, 190 + v, 0.25), 0.08, gain=0.72)
    return master_sts2(c, -29.8, -8.5, warm_lp_hz=6800.0, reverb_wet=0.18, reverb_room=0.50)


def make_inkmaw_ink_drench(_: int) -> np.ndarray:
    dur = 0.88
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    squish = load_foley("fs_216882", 46.7, 0.78, semitones=-3.0)
    if squish is not None:
        place(c, biquad_filter(squish, "lowpass", 3200.0), 0.02, gain=0.85)
    splash = load_foley("fs_50623", 12.0, 0.65, semitones=-5.0)
    if splash is not None:
        place(c, biquad_filter(splash, "lowpass", 2800.0), 0.01, gain=0.75)
    place(c, bubble_cluster(0.75, 12, (120.0, 340.0), 198), 0.06, gain=0.42)
    drop = exp_sweep(0.50, 145.0, 52.0) * np.exp(-np.arange(int(0.50 * SR)) / SR * 4.2)
    place(c, drop, 0.02, gain=0.50)
    return master_sts2(c, -32.2, -11.0, warm_lp_hz=5000.0, reverb_wet=0.20, reverb_room=0.48)


def make_inkmaw_ink_wash(v: int) -> np.ndarray:
    dur = 0.78
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR
    semi = -0.8 + v * 1.4

    # Bright refreshing seafoam wave wash + crisp crystalline clear shimmer
    splash = load_foley("fs_50623", 1.7 if v == 1 else 7.2, 0.65, semitones=semi + 2.0)
    if splash is not None:
        place(c, biquad_filter(splash, "highpass", 420.0), 0.01, gain=0.85)
    foam = band_noise(n, 2400.0, 1.0, 205 + v) * np.sin(np.minimum(1.0, t / 0.22) * math.pi * 0.5) * np.exp(-t * 3.8)
    place(c, stereo_widen(foam, 208 + v, 0.4), 0.0, gain=0.45)
    # Subtle cleansing triad sparkle (D5 - A5)
    chime = modal_hit(0.62, 587.33 * (1.0 + (v - 1) * 0.04), [1.0, 1.5, 2.0], [0.28, 0.22, 0.16], [0.5, 0.35, 0.2], 210 + v)
    place(c, stereo_widen(chime, 212 + v, 0.35), 0.06, gain=0.35)
    return master_sts2(c, -32.5, -11.5, warm_lp_hz=9200.0, reverb_wet=0.22, reverb_room=0.45)


# ---------------------------------------------------------------------------
# Group 2: All 6 Interactive Minigames + Shared UI
# ---------------------------------------------------------------------------

def make_ui_click(v: int) -> np.ndarray:
    dur = 0.11
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -0.8 + v * 1.4
    tap = load_foley("fs_704935", 0.83, 0.09, semitones=semi + 3.0, fade_in_s=0.001, fade_out_s=0.015)
    if tap is not None:
        place(c, biquad_filter(tap, "bandpass", (420.0, 6200.0)), 0.0, gain=0.95)
    body = modal_hit(0.08, 620.0 + v * 45.0, [1.0, 2.35], [0.018, 0.010], [0.7, 0.35], 300 + v, pitch_drop=0.12)
    place(c, body, 0.0, gain=0.45)
    return master_sts2(c, -33.5, -12.5, warm_lp_hz=7600.0, fade_in_s=0.001, fade_out_s=0.012)


def make_plinko_tick(v: int) -> np.ndarray:
    dur = 0.085
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    tap = load_foley("fs_369710", 0.01, 0.07, semitones=5.0 + v * 1.5, fade_in_s=0.001, fade_out_s=0.012)
    if tap is not None:
        place(c, biquad_filter(tap, "highpass", 600.0), 0.0, gain=0.85)
    wood = modal_hit(0.06, 980.0 + v * 90.0, [1.0, 2.75], [0.014, 0.008], [0.8, 0.3], 310 + v, pitch_drop=0.08)
    place(c, wood, 0.0, gain=0.62)
    return master_sts2(c, -33.5, -12.5, warm_lp_hz=7200.0, fade_in_s=0.001, fade_out_s=0.010)


def make_plinko_drop(_: int) -> np.ndarray:
    dur = 0.28
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    tap = load_foley("fs_704935", 0.83, 0.14, semitones=-1.0, fade_in_s=0.002, fade_out_s=0.02)
    if tap is not None:
        place(c, tap, 0.0, gain=0.85)
    drop = exp_sweep(0.22, 420.0, 175.0) * np.exp(-np.arange(int(0.22 * SR)) / SR * 11.0)
    place(c, drop, 0.02, gain=0.45)
    return master_sts2(c, -32.8, -11.5, warm_lp_hz=7200.0, reverb_wet=0.08, fade_in_s=0.002, fade_out_s=0.02)


def make_plinko_peg(v: int) -> np.ndarray:
    # Organic hollow wooden marimba / forest peg plink in warm pentatonic tones
    notes = [523.25, 587.33, 659.25]  # C5, D5, E5
    dur = 0.16
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    tap = load_foley("fs_369710", 0.01, 0.09, semitones=2.0 + v * 1.5, fade_in_s=0.001, fade_out_s=0.015)
    if tap is not None:
        place(c, biquad_filter(tap, "bandpass", (500.0, 4800.0)), 0.0, gain=0.60)
    marimba = modal_hit(0.14, notes[v - 1], [1.0, 3.98, 9.2], [0.048, 0.018, 0.006], [0.85, 0.28, 0.08], 320 + v, pitch_drop=0.03)
    place(c, stereo_widen(marimba, 325 + v, 0.18), 0.0, gain=0.95)
    return master_sts2(c, -33.2, -12.0, warm_lp_hz=7800.0, reverb_wet=0.10, reverb_room=0.28, fade_in_s=0.001, fade_out_s=0.015)


def make_plinko_bumper(v: int) -> np.ndarray:
    # Glowing spore-mushroom bouncy chime (+5G)
    base = 659.25 if v == 1 else 783.99  # E5 / G5
    dur = 0.42
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    boing = exp_sweep(0.16, 210.0, 380.0) * np.exp(-np.arange(int(0.16 * SR)) / SR * 12.0)
    place(c, boing, 0.0, gain=0.55)
    chime = modal_hit(0.38, base, [1.0, 1.5, 2.0, 3.0], [0.18, 0.14, 0.10, 0.06], [0.8, 0.5, 0.3, 0.15], 330 + v)
    place(c, stereo_widen(chime, 333 + v, 0.30), 0.01, gain=0.90)
    coin = load_foley("fs_368203", 0.01, 0.25, semitones=v * 1.5)
    if coin is not None:
        place(c, biquad_filter(coin, "highpass", 1200.0), 0.03, gain=0.52)
    return master_sts2(c, -31.5, -10.5, warm_lp_hz=9200.0, reverb_wet=0.18, reverb_room=0.40)


def make_clam_drop(_: int) -> np.ndarray:
    dur = 0.65
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    chain = load_foley("fs_669695", 2.6, 0.45, semitones=2.0)
    if chain is not None:
        place(c, biquad_filter(chain, "highpass", 450.0), 0.0, gain=0.72)
    splash = load_foley("fs_50623", 5.45, 0.50, semitones=-1.5)
    if splash is not None:
        place(c, splash, 0.12, gain=0.90)
    plunge = exp_sweep(0.28, 320.0, 95.0) * np.exp(-np.arange(int(0.28 * SR)) / SR * 9.0)
    place(c, plunge, 0.08, gain=0.55)
    return master_sts2(c, -31.8, -10.5, warm_lp_hz=7800.0, reverb_wet=0.14, reverb_room=0.38)


def make_clam_clamp(v: int) -> np.ndarray:
    dur = 0.34
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -1.0 + v * 1.8
    latch = load_foley("fs_480869", 2.1 if v == 1 else 4.3, 0.28, semitones=semi - 2.0, fade_in_s=0.002)
    if latch is not None:
        place(c, latch, 0.0, gain=0.95)
    jaw = modal_hit(0.22, 240.0 + v * 25.0, [1.0, 2.28, 3.9], [0.06, 0.035, 0.02], [0.85, 0.5, 0.3], 340 + v, pitch_drop=0.15)
    place(c, jaw, 0.0, gain=0.65)
    return master_sts2(c, -31.0, -9.8, warm_lp_hz=7600.0, reverb_wet=0.12, reverb_room=0.32)


def make_clam_slip(_: int) -> np.ndarray:
    dur = 0.52
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    latch = load_foley("fs_480869", 0.30, 0.22, semitones=-3.0)
    if latch is not None:
        place(c, latch, 0.0, gain=0.65)
    splash = load_foley("fs_50623", 7.2, 0.40, semitones=-2.5)
    if splash is not None:
        place(c, splash, 0.12, gain=0.82)
    drop = exp_sweep(0.32, 290.0, 118.0) * np.exp(-np.arange(int(0.32 * SR)) / SR * 6.0)
    place(c, drop, 0.04, gain=0.55)
    return master_sts2(c, -32.2, -11.0, warm_lp_hz=7200.0, reverb_wet=0.15, reverb_room=0.38)


def make_clam_winch(_: int) -> np.ndarray:
    dur = 0.72
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    rachet = load_foley("fs_789060", 17.15, 0.68, semitones=-1.5)
    if rachet is not None:
        place(c, biquad_filter(rachet, "bandpass", (320.0, 5600.0)), 0.0, gain=0.88)
    chain = load_foley("fs_669695", 7.6, 0.68, semitones=0.0)
    if chain is not None:
        place(c, biquad_filter(chain, "bandpass", (420.0, 6400.0)), 0.02, gain=0.68)
    return master_sts2(c, -32.5, -11.2, warm_lp_hz=7600.0, reverb_wet=0.12, reverb_room=0.35)


def make_bilge_probe(v: int) -> np.ndarray:
    dur = 0.36
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -1.0 + v * 1.6
    metal = load_foley("fs_244985", 0.01 if v == 1 else 0.68, 0.25, semitones=semi - 4.0)
    if metal is not None:
        place(c, biquad_filter(metal, "lowpass", 4400.0), 0.0, gain=0.80)
    splash = load_foley("fs_50623", 1.72 if v == 1 else 5.48, 0.30, semitones=semi + 1.0)
    if splash is not None:
        place(c, splash, 0.04, gain=0.72)
    return master_sts2(c, -32.2, -11.0, warm_lp_hz=7400.0, reverb_wet=0.14, reverb_room=0.38)


def make_bilge_flood(_: int) -> np.ndarray:
    dur = 0.68
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    for i, off in enumerate((0.0, 0.075, 0.15, 0.23)):
        hit = modal_hit(0.14, 340.0 + i * 75.0, [1.0, 2.15], [0.045, 0.025], [0.7, 0.3], 350 + i)
        place(c, hit, off, gain=0.65 - i * 0.06, pan=-0.35 + i * 0.23)
    splash = load_foley("fs_737644", 2.7, 0.60, semitones=1.0)
    if splash is not None:
        place(c, biquad_filter(splash, "bandpass", (280.0, 5200.0)), 0.05, gain=0.80)
    return master_sts2(c, -31.8, -10.8, warm_lp_hz=7800.0, reverb_wet=0.18, reverb_room=0.45)


def make_bilge_flag(v: int) -> np.ndarray:
    dur = 0.18
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    latch = load_foley("fs_480869", 6.08 if v == 1 else 0.32, 0.15, semitones=3.0 if v == 1 else -1.5, fade_in_s=0.001)
    if latch is not None:
        place(c, biquad_filter(latch, "highpass", 520.0), 0.0, gain=0.88)
    pin = modal_hit(0.12, 880.0 if v == 1 else 660.0, [1.0, 2.5], [0.035, 0.015], [0.65, 0.3], 360 + v)
    place(c, pin, 0.0, gain=0.55)
    return master_sts2(c, -33.2, -12.0, warm_lp_hz=8200.0, fade_in_s=0.001, fade_out_s=0.015)


def make_bilge_mine(_: int) -> np.ndarray:
    dur = 1.15
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    boom = load_foley("fs_165808", 2.15, 1.05, semitones=-1.5)
    if boom is not None:
        place(c, biquad_filter(boom, "lowpass", 5200.0), 0.0, gain=0.95)
    splash = load_foley("fs_737644", 10.75, 0.90, semitones=-3.0)
    if splash is not None:
        place(c, splash, 0.06, gain=0.75)
    sub = exp_sweep(0.65, 125.0, 32.0) * np.exp(-np.arange(int(0.65 * SR)) / SR * 4.0)
    place(c, sub, 0.0, gain=0.90)
    return master_sts2(c, -28.8, -7.5, warm_lp_hz=6800.0, reverb_wet=0.22, reverb_room=0.55)


def make_loom_rune_step(v: int) -> np.ndarray:
    # 4 ascending mossy-stone arcane harp notes (D4, F4, A4, C5)
    freqs = [293.66, 349.23, 440.00, 523.25]
    dur = 0.48
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    rune = load_foley("fs_743246", 0.0, 0.22, semitones=-2.0 + v * 1.4, fade_in_s=0.002)
    if rune is not None:
        place(c, biquad_filter(rune, "bandpass", (260.0, 4800.0)), 0.0, gain=0.72)
    harp = modal_hit(0.45, freqs[v - 1], [1.0, 2.0, 3.0, 4.02], [0.24, 0.16, 0.09, 0.05], [0.85, 0.42, 0.20, 0.10], 370 + v)
    place(c, stereo_widen(harp, 375 + v, 0.28), 0.01, gain=0.95)
    return master_sts2(c, -32.2, -11.2, warm_lp_hz=8600.0, reverb_wet=0.22, reverb_room=0.48)


def make_loom_undo(_: int) -> np.ndarray:
    dur = 0.28
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    rune = load_foley("fs_743246", 0.0, 0.22, semitones=-4.0, fade_in_s=0.002)
    if rune is not None:
        place(c, biquad_filter(rune, "bandpass", (220.0, 4200.0)), 0.0, gain=0.88)
    tone = modal_hit(0.24, 246.94, [1.0, 1.98], [0.10, 0.05], [0.75, 0.25], 379, pitch_drop=-0.06)
    place(c, tone, 0.01, gain=0.68)
    return master_sts2(c, -32.8, -11.8, warm_lp_hz=6800.0, reverb_wet=0.14, reverb_room=0.35)


def make_loom_weave(_: int) -> np.ndarray:
    # Lush mossy D-minor-9 arcane chord bloom
    dur = 1.15
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    for i, f in enumerate([293.66, 349.23, 440.0, 523.25, 659.25]):
        note = modal_hit(0.95, f, [1.0, 2.0, 3.0], [0.46, 0.28, 0.14], [0.75, 0.35, 0.15], 380 + i)
        place(c, stereo_widen(note, 385 + i, 0.35), i * 0.045, gain=0.52, pan=-0.4 + i * 0.2)
    rune = load_foley("fs_743246", 0.0, 0.22, semitones=-4.0)
    if rune is not None:
        place(c, rune, 0.0, gain=0.55)
    return master_sts2(c, -31.2, -10.5, warm_lp_hz=8800.0, reverb_wet=0.32, reverb_room=0.62)


def make_cauldron_countdown(_: int) -> np.ndarray:
    dur = 0.42
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    bronze = modal_hit(0.38, 392.0, [1.0, 2.02, 2.76, 4.18], [0.22, 0.15, 0.09, 0.05], [0.85, 0.45, 0.25, 0.12], 391)
    place(c, stereo_widen(bronze, 392, 0.24), 0.0, gain=0.95)
    metal = load_foley("fs_244985", 0.0, 0.18, semitones=-6.0)
    if metal is not None:
        place(c, biquad_filter(metal, "bandpass", (280.0, 3200.0)), 0.0, gain=0.45)
    return master_sts2(c, -31.8, -10.5, warm_lp_hz=7600.0, reverb_wet=0.20, reverb_room=0.48)


def make_cauldron_gong(_: int) -> np.ndarray:
    dur = 1.45
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    # Ancient bronze tripod gong + boiling cauldron surge
    gong = modal_hit(1.38, 174.61, [1.0, 1.51, 2.02, 2.73, 3.61, 4.88],
                     [0.78, 0.58, 0.42, 0.30, 0.20, 0.12],
                     [0.95, 0.62, 0.45, 0.30, 0.18, 0.10], 395, pitch_drop=0.025)
    place(c, stereo_widen(gong, 396, 0.34, 8.0), 0.0, gain=0.95)
    anvil = load_foley("fs_321889", 18.18, 0.75, semitones=-7.0)
    if anvil is not None:
        place(c, biquad_filter(anvil, "lowpass", 3600.0), 0.0, gain=0.58)
    bub = load_foley("fs_539823", 3.05, 0.90, semitones=-2.0)
    if bub is not None:
        place(c, bub, 0.12, gain=0.42)
    return master_sts2(c, -29.8, -8.5, warm_lp_hz=7400.0, reverb_wet=0.28, reverb_room=0.65)


def make_cauldron_grab(v: int) -> np.ndarray:
    dur = 0.44
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -1.0 + v * 1.8
    splash = load_foley("fs_50623", 1.7 if v == 1 else 12.0, 0.35, semitones=semi + 1.0)
    if splash is not None:
        place(c, splash, 0.0, gain=0.78)
    coins = load_foley("fs_558991", 0.55, 0.38, semitones=semi)
    if coins is not None:
        place(c, biquad_filter(coins, "highpass", 750.0), 0.03, gain=0.88)
    return master_sts2(c, -31.5, -10.2, warm_lp_hz=8800.0, reverb_wet=0.14, reverb_room=0.35)


def make_cauldron_miss(_: int) -> np.ndarray:
    dur = 0.42
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    thud = modal_hit(0.28, 162.0, [1.0, 1.82], [0.09, 0.04], [0.85, 0.35], 399, pitch_drop=0.12)
    place(c, thud, 0.0, gain=0.78)
    steam = load_foley("fs_234782", 0.58, 0.35, semitones=2.0)
    if steam is not None:
        place(c, biquad_filter(steam, "bandpass", (600.0, 4800.0)), 0.04, gain=0.62)
    return master_sts2(c, -32.2, -11.0, warm_lp_hz=7200.0, reverb_wet=0.14, reverb_room=0.38)


def make_rps_pump(v: int) -> np.ndarray:
    dur = 0.22
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    punch = load_foley("fs_399183", 0.02, 0.18, semitones=2.5 + v * 1.5, fade_in_s=0.002)
    if punch is not None:
        place(c, biquad_filter(punch, "lowpass", 2800.0), 0.0, gain=0.80)
    thump = exp_sweep(0.14, 185.0 + v * 18.0, 68.0) * np.exp(-np.arange(int(0.14 * SR)) / SR * 16.0)
    place(c, thump, 0.0, gain=0.80)
    return master_sts2(c, -31.5, -10.0, warm_lp_hz=6200.0, reverb_wet=0.08, fade_in_s=0.002, fade_out_s=0.02)


def make_rps_reveal(_: int) -> np.ndarray:
    dur = 0.34
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    whip = load_foley("fs_529925", 0.04, 0.22, semitones=1.5)
    if whip is not None:
        place(c, biquad_filter(whip, "bandpass", (320.0, 6200.0)), 0.0, gain=0.78)
    snap = modal_hit(0.24, 523.25, [1.0, 1.5, 2.5], [0.09, 0.06, 0.035], [0.75, 0.45, 0.25], 405, pitch_drop=0.08)
    place(c, stereo_widen(snap, 406, 0.22), 0.01, gain=0.80)
    return master_sts2(c, -30.5, -9.2, warm_lp_hz=8400.0, reverb_wet=0.14, reverb_room=0.36)


def make_minigame_win(v: int) -> np.ndarray:
    # Warm golden arpeggio + authentic coin cascade (STS2 reward energy)
    dur = 0.96
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    notes = [523.25, 659.25, 783.99, 1046.50] if v == 1 else [587.33, 739.99, 880.00, 1174.66]
    for i, f in enumerate(notes):
        bell = modal_hit(0.65, f, [1.0, 2.0, 3.0], [0.30, 0.16, 0.08], [0.80, 0.35, 0.14], 410 + v * 10 + i)
        place(c, stereo_widen(bell, 415 + i, 0.30), i * 0.068, gain=0.68, pan=-0.30 + i * 0.20)
    coins = load_foley("fs_558991", 0.48, 0.72, semitones=(v - 1) * 1.5)
    if coins is not None:
        place(c, biquad_filter(coins, "highpass", 900.0), 0.06, gain=0.62)
    return master_sts2(c, -30.8, -9.8, warm_lp_hz=9200.0, reverb_wet=0.22, reverb_room=0.48)


def make_minigame_lose(_: int) -> np.ndarray:
    dur = 0.62
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    for i, f in enumerate([293.66, 233.08]):
        m = modal_hit(0.36, f, [1.0, 1.98], [0.16, 0.08], [0.85, 0.30], 425 + i, pitch_drop=-0.04)
        place(c, m, i * 0.14, gain=0.75)
    knock = load_foley("fs_369710", 0.0, 0.22, semitones=-5.0)
    if knock is not None:
        place(c, knock, 0.0, gain=0.62)
    return master_sts2(c, -32.0, -10.8, warm_lp_hz=6200.0, reverb_wet=0.16, reverb_room=0.40)


# ---------------------------------------------------------------------------
# Group 3: Boss Gaps (Human Face Tower, Gravetide Extras, Fogmog, Bowlbug)
# ---------------------------------------------------------------------------

def make_tower_rotate(v: int) -> np.ndarray:
    dur = 1.68
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -1.5 + v * 1.4

    # Massive stone monolith turntable grinding + heavy lock-in thud at end
    grind = load_foley("fs_530988", 0.05 if v == 1 else 0.60, 1.55, semitones=semi - 3.5)
    if grind is not None:
        place(c, biquad_filter(grind, "lowpass", 2800.0), 0.02, gain=0.95)
    door = load_foley("fs_578491", 5.8 if v == 1 else 9.2, 1.50, semitones=semi - 2.0)
    if door is not None:
        place(c, biquad_filter(door, "lowpass", 2400.0), 0.04, gain=0.78)
    # Lock-in stone stop thud near end
    lock = load_foley("fs_512243", 0.36 if v == 1 else 6.65, 0.42, semitones=semi - 5.0)
    if lock is not None:
        place(c, biquad_filter(lock, "lowpass", 1800.0), 1.18, gain=0.72)
    sub = exp_sweep(0.45, 76.0, 36.0) * np.exp(-np.arange(int(0.45 * SR)) / SR * 4.5)
    place(c, sub, 1.18, gain=0.65)
    return master_sts2(c, -30.5, -9.0, warm_lp_hz=4800.0, reverb_wet=0.25, reverb_room=0.62)


def make_tower_whip_rotate(_: int) -> np.ndarray:
    dur = 0.82
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    grind = load_foley("fs_530988", 0.08, 0.72, semitones=2.0)
    if grind is not None:
        place(c, biquad_filter(grind, "lowpass", 3600.0), 0.0, gain=0.90)
    slam = load_foley("fs_512243", 4.16, 0.48, semitones=-4.0)
    if slam is not None:
        place(c, biquad_filter(slam, "lowpass", 2400.0), 0.34, gain=0.88)
    sub = exp_sweep(0.36, 98.0, 38.0) * np.exp(-np.arange(int(0.36 * SR)) / SR * 6.0)
    place(c, sub, 0.34, gain=0.82)
    return master_sts2(c, -29.5, -8.2, warm_lp_hz=5600.0, reverb_wet=0.22, reverb_room=0.55)


def make_tower_face_shatter(_: int) -> np.ndarray:
    dur = 1.48
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    smash = load_foley("fs_512243", 4.15, 1.25, semitones=-2.5)
    if smash is not None:
        place(c, smash, 0.0, gain=0.95)
    crumble = load_foley("fs_262118", 0.0, 1.30, semitones=-1.5)
    if crumble is not None:
        place(c, crumble, 0.14, gain=0.85)
    crack = load_foley("fs_719973", 0.0, 0.55, semitones=-4.0)
    if crack is not None:
        place(c, biquad_filter(crack, "bandpass", (400.0, 5200.0)), 0.01, gain=0.70)
    sub = exp_sweep(0.75, 115.0, 32.0) * np.exp(-np.arange(int(0.75 * SR)) / SR * 3.6)
    place(c, sub, 0.0, gain=0.95)
    return master_sts2(c, -28.8, -7.2, warm_lp_hz=6800.0, reverb_wet=0.26, reverb_room=0.65)


def make_tower_bastion_bolt(v: int) -> np.ndarray:
    # v=1 unbolt (metallic snap + stone release), v=2 rebolt (heavy lock slam)
    dur = 0.62
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    latch = load_foley("fs_480869", 2.10 if v == 1 else 4.30, 0.45, semitones=-5.0 if v == 1 else -7.0)
    if latch is not None:
        place(c, latch, 0.0, gain=0.92)
    anvil = load_foley("fs_321889", 10.85 if v == 1 else 14.40, 0.48, semitones=-4.0 if v == 1 else -8.0)
    if anvil is not None:
        place(c, biquad_filter(anvil, "lowpass", 4200.0), 0.04, gain=0.72)
    stone = load_foley("fs_743262", 0.05, 0.36, semitones=-3.0)
    if stone is not None:
        place(c, stone, 0.10, gain=0.60)
    return master_sts2(c, -30.2, -8.8, warm_lp_hz=6800.0, reverb_wet=0.20, reverb_room=0.52)


def make_tower_lament_wail(v: int) -> np.ndarray:
    # Eerie hollow stone-cathedral ghostly wail for Lament face
    dur = 1.18
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR
    f0 = 330.0 if v == 1 else 293.66
    env = np.sin(np.minimum(1.0, t / 0.25) * math.pi * 0.5) * np.exp(-np.maximum(0.0, t - 0.30) * 2.5)
    f_curve = f0 * (1.0 - 0.14 * (t / dur) + 0.025 * np.sin(2 * math.pi * 5.8 * t))
    ph = 2.0 * math.pi * np.cumsum(f_curve) / SR
    voice = (0.72 * np.sin(ph) + 0.32 * np.sin(ph * 1.498) + 0.18 * np.sin(ph * 2.01)) * env
    breath = band_noise(n, 1150.0, 0.75, 450 + v) * env * 0.35
    sig = stereo_widen((voice + breath).astype(np.float32), 455 + v, 0.38, 11.0)
    sig = run_board(sig, Pedalboard([Chorus(rate_hz=1.4, depth=0.4, mix=0.45)]))
    place(c, sig, 0.0, gain=0.95)
    return master_sts2(c, -31.2, -10.2, warm_lp_hz=5800.0, reverb_wet=0.38, reverb_room=0.78)


def make_gravetide_goop(v: int) -> np.ndarray:
    dur = 0.88
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -1.5 + v * 1.5
    squish = load_foley("fs_216882", 63.4 if v == 1 else 21.1, 0.78, semitones=semi - 3.5)
    if squish is not None:
        place(c, biquad_filter(squish, "bandpass", (130.0, 2400.0)), 0.01, gain=0.98)
    bub = load_foley("fs_539823", 1.55 if v == 1 else 3.10, 0.68, semitones=semi - 6.0)
    if bub is not None:
        place(c, biquad_filter(bub, "lowpass", 1500.0), 0.06, gain=0.72)
    splash = load_foley("fs_50623", 11.95 if v == 1 else 5.45, 0.55, semitones=semi - 5.5)
    if splash is not None:
        place(c, biquad_filter(splash, "lowpass", 2200.0), 0.04, gain=0.65)
    spit = exp_sweep(0.32, 185.0, 56.0) * np.exp(-np.arange(int(0.32 * SR)) / SR * 7.0)
    place(c, spit, 0.01, gain=0.68)
    return master_sts2(c, -30.8, -9.2, warm_lp_hz=4400.0, reverb_wet=0.18, reverb_room=0.48)


def make_gravetide_summon(_: int) -> np.ndarray:
    dur = 1.25
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    rumble = exp_sweep(0.98, 48.0, 108.0) * np.maximum(0.0, np.sin(np.linspace(0, math.pi, int(0.98 * SR)))) ** 1.3
    place(c, stereo_widen(rumble, 468, 0.30), 0.0, gain=0.95)
    squish = load_foley("fs_216882", 46.7, 1.12, semitones=-5.0)
    if squish is not None:
        place(c, biquad_filter(squish, "lowpass", 2400.0), 0.06, gain=0.92)
    bub = load_foley("fs_539823", 3.05, 1.0, semitones=-7.0)
    if bub is not None:
        place(c, biquad_filter(bub, "lowpass", 1400.0), 0.12, gain=0.62)
    return master_sts2(c, -30.5, -9.2, warm_lp_hz=4000.0, reverb_wet=0.22, reverb_room=0.58)


def make_fogmog_heal(_: int) -> np.ndarray:
    dur = 1.12
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR
    # Warm dark-forest mist shimmer + ascending fifth chime
    mist = band_noise(n, 980.0, 0.9, 472) * np.sin(np.minimum(1.0, t / 0.32) * math.pi * 0.5) * np.exp(-np.maximum(0.0, t - 0.35) * 3.0)
    place(c, stereo_widen(mist, 473, 0.40), 0.0, gain=0.55)
    for i, f in enumerate([261.63, 392.0, 523.25]):
        tone = modal_hit(0.85, f, [1.0, 2.0], [0.42, 0.24], [0.75, 0.28], 475 + i)
        place(c, stereo_widen(tone, 478 + i, 0.32), 0.08 + i * 0.09, gain=0.62)
    return master_sts2(c, -32.2, -11.2, warm_lp_hz=7200.0, reverb_wet=0.30, reverb_room=0.60)


def make_bowlbug_disrupt(_: int) -> np.ndarray:
    dur = 0.88
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR
    # Chitinous insectile rattle + echoing hive pulse
    mod = 0.55 + 0.45 * np.sin(2 * math.pi * 24.0 * t)
    env = (1.0 - np.exp(-t * 14.0)) * np.exp(-t * 3.2)
    buzz = band_noise(n, 1450.0, 0.65, 481) * mod * env
    place(c, stereo_widen(buzz.astype(np.float32), 482, 0.34), 0.0, gain=0.80)
    rachet = load_foley("fs_789060", 14.55, 0.60, semitones=5.0)
    if rachet is not None:
        place(c, biquad_filter(rachet, "bandpass", (650.0, 5400.0)), 0.02, gain=0.72)
    sub = exp_sweep(0.45, 138.0, 62.0) * np.exp(-np.arange(int(0.45 * SR)) / SR * 5.0)
    place(c, sub, 0.02, gain=0.62)
    return master_sts2(c, -31.0, -9.8, warm_lp_hz=7600.0, reverb_wet=0.20, reverb_room=0.48)


# ---------------------------------------------------------------------------
# Group 4: P2 Depths & Act 2-3 Monsters & Signature Powers
# ---------------------------------------------------------------------------

def make_crystal_shatter(v: int) -> np.ndarray:
    dur = 0.82
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -0.8 + v * 1.8
    glass = load_foley("fs_221528" if v == 1 else "fs_336425", 0.30 if v == 1 else 0.0, 0.72, semitones=semi + 2.0)
    if glass is not None:
        place(c, biquad_filter(glass, "highpass", 420.0), 0.0, gain=0.92)
    for i, f in enumerate([1318.5, 1760.0, 2349.3]):
        sh = modal_hit(0.45, f * (1 + v * 0.05), [1.0, 1.48, 2.31], [0.16, 0.11, 0.07], [0.6, 0.4, 0.2], 500 + v * 5 + i)
        place(c, stereo_widen(sh, 505 + i, 0.38), 0.02 + i * 0.045, gain=0.45, pan=-0.35 + i * 0.35)
    return master_sts2(c, -30.8, -9.5, warm_lp_hz=10400.0, reverb_wet=0.20, reverb_room=0.48)


def make_stone_crumble(v: int) -> np.ndarray:
    dur = 0.76
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -1.5 + v * 2.0
    rock = load_foley("fs_262118" if v == 1 else "fs_512243", 0.02 if v == 1 else 2.60, 0.68, semitones=semi - 1.5)
    if rock is not None:
        place(c, biquad_filter(rock, "lowpass", 4800.0), 0.0, gain=0.92)
    slide = load_foley("fs_743262", 0.05, 0.36, semitones=semi - 2.0)
    if slide is not None:
        place(c, slide, 0.06, gain=0.60)
    thud = exp_sweep(0.28, 112.0, 42.0) * np.exp(-np.arange(int(0.28 * SR)) / SR * 7.0)
    place(c, thud, 0.01, gain=0.65)
    return master_sts2(c, -30.8, -9.2, warm_lp_hz=6400.0, reverb_wet=0.18, reverb_room=0.46)


def make_myco_pulse(v: int) -> np.ndarray:
    dur = 0.88
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR
    # Organic wooden-root sap pulse + woody resonance (no bright bloops)
    base = 146.83 if v == 1 else 196.0
    env = np.sin(np.minimum(1.0, t / 0.18) * math.pi * 0.5) * np.exp(-np.maximum(0.0, t - 0.22) * 3.0)
    thrum = (0.75 * np.sin(2 * math.pi * base * t) + 0.35 * np.sin(2 * math.pi * base * 1.5 * t) + 0.18 * np.sin(2 * math.pi * base * 2.0 * t)) * env
    place(c, stereo_widen(thrum.astype(np.float32), 515 + v, 0.30), 0.0, gain=0.95)
    wood = load_foley("fs_369710", 0.0, 0.32, semitones=-5.0 + v * 2.0)
    if wood is not None:
        place(c, biquad_filter(wood, "lowpass", 2600.0), 0.02, gain=0.68)
    creak = load_foley("fs_743246", 0.0, 0.24, semitones=-7.0 + v * 2.0)
    if creak is not None:
        place(c, biquad_filter(creak, "lowpass", 2000.0), 0.10, gain=0.52)
    return master_sts2(c, -31.8, -10.8, warm_lp_hz=5400.0, reverb_wet=0.24, reverb_room=0.52)


def make_radio_signal(v: int) -> np.ndarray:
    # Dark underwater radio static burst + ghostly sonar chime
    dur = 0.52
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    stat = load_foley("fs_235431", 0.95 if v == 1 else 2.75, 0.38, semitones=-1.0 + v * 2.0)
    if stat is not None:
        place(c, biquad_filter(stat, "bandpass", (550.0, 4400.0)), 0.0, gain=0.68)
    ping_f = 880.0 if v == 1 else 1174.66
    ping = modal_hit(0.46, ping_f, [1.0, 2.01], [0.22, 0.10], [0.85, 0.28], 522 + v)
    place(c, stereo_widen(ping, 524 + v, 0.32), 0.04, gain=0.82)
    c = run_board(c, Pedalboard([Delay(delay_seconds=0.11, feedback=0.28, mix=0.22)]))
    return master_sts2(c, -32.2, -11.0, warm_lp_hz=7600.0, reverb_wet=0.22, reverb_room=0.52)


def make_shadow_whisper(v: int) -> np.ndarray:
    dur = 0.68
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR
    whoosh = band_noise(n, 980.0 + v * 220.0, 0.85, 530 + v) * np.sin(np.minimum(1.0, t / 0.18) * math.pi * 0.5) * np.exp(-t * 4.2)
    place(c, stereo_widen(whoosh, 533 + v, 0.42, 9.0), 0.0, gain=0.78)
    chime = modal_hit(0.56, 392.0 if v == 1 else 493.88, [1.0, 1.498, 2.0], [0.26, 0.18, 0.10], [0.65, 0.38, 0.18], 536 + v)
    place(c, stereo_widen(chime, 538 + v, 0.35), 0.04, gain=0.68)
    c = run_board(c, Pedalboard([Chorus(rate_hz=1.6, depth=0.35, mix=0.38)]))
    return master_sts2(c, -32.2, -11.2, warm_lp_hz=6800.0, reverb_wet=0.30, reverb_room=0.62, fade_in_s=0.016)


def make_silk_weave(v: int) -> np.ndarray:
    # v=1 organic taut silk-thread wrap & pluck, v=2 crisp silk thread snip/unbind
    dur = 0.44
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR
    if v == 1:
        # Organic silk thread draw friction + delicate harp-like taut string tension
        swish = band_noise(n, 2800.0, 0.72, 542) * np.sin(np.minimum(1.0, t / 0.08) * math.pi * 0.5) * np.exp(-t * 6.5)
        place(c, stereo_widen(swish, 543, 0.35), 0.0, gain=0.72)
        pluck1 = modal_hit(0.28, 659.25, [1.0, 2.0, 3.01], [0.12, 0.07, 0.035], [0.75, 0.32, 0.14], 541)
        pluck2 = modal_hit(0.30, 880.00, [1.0, 2.0, 3.02], [0.14, 0.08, 0.04], [0.68, 0.28, 0.12], 546)
        place(c, stereo_widen(pluck1, 547, 0.25), 0.02, gain=0.65)
        place(c, stereo_widen(pluck2, 548, 0.28), 0.10, gain=0.60)
    else:
        snip = load_foley("fs_629513", 0.50, 0.30, semitones=2.0)
        if snip is not None:
            place(c, biquad_filter(snip, "highpass", 650.0), 0.0, gain=0.85)
        pluck = modal_hit(0.35, 987.77, [1.0, 2.0, 3.02], [0.14, 0.08, 0.04], [0.75, 0.35, 0.15], 544)
        place(c, stereo_widen(pluck, 545, 0.28), 0.02, gain=0.72)
    return master_sts2(c, -32.6, -11.5, warm_lp_hz=8800.0, reverb_wet=0.18, reverb_room=0.40)


def make_water_jet(v: int) -> np.ndarray:
    dur = 0.72
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -0.8 + v * 1.5
    splash = load_foley("fs_737644" if v == 1 else "fs_50623", 2.65 if v == 1 else 12.0, 0.62, semitones=semi + 1.0)
    if splash is not None:
        place(c, biquad_filter(splash, "bandpass", (320.0, 6200.0)), 0.0, gain=0.92)
    steam = load_foley("fs_234782", 0.52, 0.52, semitones=semi - 2.0)
    if steam is not None:
        place(c, biquad_filter(steam, "bandpass", (600.0, 5400.0)), 0.02, gain=0.65)
    return master_sts2(c, -31.2, -10.0, warm_lp_hz=8200.0, reverb_wet=0.16, reverb_room=0.42)


def make_soul_hatch(_: int) -> np.ndarray:
    dur = 0.92
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    # 6 eerie ghostly crystal/water hatch pops (no arcade sine bloops)
    bub = load_foley("fs_539823", 3.10, 0.75, semitones=-1.5)
    if bub is not None:
        place(c, biquad_filter(bub, "bandpass", (240.0, 2800.0)), 0.0, gain=0.82)
    for i, f in enumerate([329.63, 392.0, 493.88, 587.33, 659.25, 783.99]):
        off = i * 0.082
        ch = modal_hit(0.38, f, [1.0, 1.5, 2.02], [0.20, 0.12, 0.06], [0.62, 0.35, 0.16], 560 + i)
        place(c, stereo_widen(ch, 566 + i, 0.36), off, gain=0.48, pan=-0.50 + i * 0.20)
    return master_sts2(c, -31.5, -10.2, warm_lp_hz=8200.0, reverb_wet=0.28, reverb_room=0.58)


# ---------------------------------------------------------------------------
# Group 5: Card Overlays & Combat VFX
# ---------------------------------------------------------------------------

def make_card_ice_crack(v: int) -> np.ndarray:
    dur = 0.54
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    ice = load_foley("fs_719973", 0.01, 0.48, semitones=-0.8 + v * 2.0)
    if ice is not None:
        place(c, biquad_filter(ice, "highpass", 360.0), 0.0, gain=0.95)
    frost = modal_hit(0.35, 1975.5 * (1 + (v - 1) * 0.08), [1.0, 1.62], [0.12, 0.07], [0.45, 0.25], 600 + v)
    place(c, stereo_widen(frost, 603 + v, 0.32), 0.02, gain=0.40)
    return master_sts2(c, -31.5, -10.2, warm_lp_hz=9600.0, reverb_wet=0.16, reverb_room=0.40)


def make_card_flame_snuff(v: int) -> np.ndarray:
    dur = 0.56
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    steam = load_foley("fs_234782", 0.55 if v == 1 else 0.25, 0.48, semitones=1.0 if v == 1 else -3.0)
    if steam is not None:
        place(c, biquad_filter(steam, "bandpass", (520.0, 6400.0)), 0.0, gain=0.90)
    whoosh = exp_sweep(0.24, 240.0 if v == 1 else 140.0, 90.0 if v == 1 else 320.0) * np.exp(-np.arange(int(0.24 * SR)) / SR * 8.0)
    place(c, whoosh, 0.0, gain=0.55)
    return master_sts2(c, -32.2, -11.0, warm_lp_hz=8200.0, reverb_wet=0.14, reverb_room=0.38)


def make_card_ink_wash(v: int) -> np.ndarray:
    dur = 0.52
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR
    splash = load_foley("fs_50623", 1.72 if v == 1 else 7.22, 0.42, semitones=1.5 if v == 1 else -2.0)
    if splash is not None:
        place(c, biquad_filter(splash, "bandpass", (350.0, 5600.0)), 0.0, gain=0.82)
    brush = band_noise(n, 1650.0, 0.9, 610 + v) * np.sin(np.minimum(1.0, t / 0.12) * math.pi * 0.5) * np.exp(-t * 6.5)
    place(c, stereo_widen(brush, 613 + v, 0.34), 0.0, gain=0.52)
    return master_sts2(c, -32.5, -11.5, warm_lp_hz=8000.0, reverb_wet=0.15, reverb_room=0.38)


def make_card_collision_impact(_: int) -> np.ndarray:
    dur = 0.78
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    # Heavy Ironclad head-on metallic/stone shockwave clash
    punch = load_foley("fs_399183", 0.01, 0.60, semitones=-2.5)
    if punch is not None:
        place(c, punch, 0.0, gain=0.95)
    anvil = load_foley("fs_321889", 18.18, 0.65, semitones=-5.0)
    if anvil is not None:
        place(c, biquad_filter(anvil, "bandpass", (240.0, 4800.0)), 0.0, gain=0.72)
    rock = load_foley("fs_512243", 0.38, 0.55, semitones=-3.0)
    if rock is not None:
        place(c, biquad_filter(rock, "lowpass", 3600.0), 0.01, gain=0.65)
    sub = exp_sweep(0.48, 138.0, 36.0) * np.exp(-np.arange(int(0.48 * SR)) / SR * 6.0)
    place(c, sub, 0.0, gain=0.95)
    return master_sts2(c, -28.8, -7.4, warm_lp_hz=7600.0, reverb_wet=0.18, reverb_room=0.45)


# ---------------------------------------------------------------------------
# Group 6: Tactile Mechanical & Ritual Events
# ---------------------------------------------------------------------------

def make_event_bite_chomp(v: int) -> np.ndarray:
    # Heavy toothed wooden mimic chest snapping shut + bone crunch (zero vocal cartooniness)
    dur = 0.56
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    semi = -1.2 + v * 1.6
    wood = load_foley("fs_369710", 0.0, 0.30, semitones=semi - 6.0)
    if wood is not None:
        place(c, biquad_filter(wood, "lowpass", 3600.0), 0.0, gain=0.95)
    latch = load_foley("fs_480869", 2.12 if v == 1 else 4.32, 0.26, semitones=semi - 4.5)
    if latch is not None:
        place(c, latch, 0.01, gain=0.82)
    crunch = load_foley("fs_719973", 0.01, 0.34, semitones=semi - 7.0)
    if crunch is not None:
        place(c, biquad_filter(crunch, "lowpass", 3400.0), 0.02, gain=0.72)
    sub = exp_sweep(0.22, 165.0, 48.0) * np.exp(-np.arange(int(0.22 * SR)) / SR * 11.0)
    place(c, sub, 0.0, gain=0.80)
    return master_sts2(c, -30.5, -9.2, warm_lp_hz=6800.0, reverb_wet=0.14, reverb_room=0.35)


def make_event_vending_clunk(v: int) -> np.ndarray:
    # v=1 coin vend dispense clunk, v=2 angry cabinet kick slam
    dur = 0.72
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    if v == 1:
        coin = load_foley("fs_696745", 1.25, 0.52, semitones=0.0)
        if coin is not None:
            place(c, coin, 0.0, gain=0.95)
        latch = load_foley("fs_480869", 2.12, 0.28, semitones=-2.0)
        if latch is not None:
            place(c, latch, 0.28, gain=0.72)
    else:
        kick = load_foley("fs_637820", 5.10, 0.62, semitones=-1.5)
        if kick is not None:
            place(c, kick, 0.0, gain=0.95)
        coins = load_foley("fs_558991", 0.52, 0.45, semitones=-1.0)
        if coins is not None:
            place(c, coins, 0.14, gain=0.55)
    return master_sts2(c, -31.0, -9.5, warm_lp_hz=7600.0, reverb_wet=0.14, reverb_room=0.38)


def make_event_anvil_stamp(v: int) -> np.ndarray:
    dur = 0.76
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    anvil = load_foley("fs_321889", 18.18 if v == 1 else 10.85, 0.70, semitones=-1.0 + v * 1.5)
    if anvil is not None:
        place(c, biquad_filter(anvil, "lowpass", 6800.0), 0.0, gain=0.95)
    repair = load_foley("fs_244985", 0.68, 0.35, semitones=-2.0)
    if repair is not None:
        place(c, repair, 0.02, gain=0.52)
    return master_sts2(c, -31.2, -9.8, warm_lp_hz=8400.0, reverb_wet=0.20, reverb_room=0.48)


def make_event_clock_chime(v: int) -> np.ndarray:
    dur = 0.68
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    ticks = load_foley("fs_790019", 9.2 if v == 1 else 7.1, 0.55, semitones=0.0)
    if ticks is not None:
        place(c, biquad_filter(ticks, "highpass", 420.0), 0.0, gain=0.85)
    chime = modal_hit(0.55, 783.99 if v == 1 else 659.25, [1.0, 2.01, 3.04], [0.28, 0.16, 0.09], [0.72, 0.35, 0.15], 630 + v)
    place(c, stereo_widen(chime, 633 + v, 0.25), 0.08, gain=0.72)
    return master_sts2(c, -32.2, -11.0, warm_lp_hz=8600.0, reverb_wet=0.18, reverb_room=0.42)


def make_event_coin_scale(v: int) -> np.ndarray:
    dur = 0.74
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    if v == 1:
        bal = load_foley("fs_770106", 5.55, 0.68, semitones=0.0)
        if bal is not None:
            place(c, biquad_filter(bal, "highpass", 520.0), 0.0, gain=0.92)
    else:
        coins = load_foley("fs_558991", 0.50, 0.68, semitones=0.5)
        if coins is not None:
            place(c, biquad_filter(coins, "highpass", 650.0), 0.0, gain=0.95)
    return master_sts2(c, -32.0, -10.8, warm_lp_hz=9200.0, reverb_wet=0.14, reverb_room=0.35)


def make_event_scissors_snip(v: int) -> np.ndarray:
    dur = 0.42
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    snip = load_foley("fs_629513", 0.50 if v == 1 else 1.54, 0.36, semitones=-0.5 + v * 1.2)
    if snip is not None:
        place(c, biquad_filter(snip, "highpass", 480.0), 0.0, gain=0.95)
    return master_sts2(c, -32.2, -11.0, warm_lp_hz=9200.0, reverb_wet=0.10, reverb_room=0.28)


def make_event_electric_zap(v: int) -> np.ndarray:
    dur = 0.56
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR
    # Relay click + electric arc crackle + warm capacitor hum
    latch = load_foley("fs_480869", 2.12, 0.14, semitones=3.0)
    if latch is not None:
        place(c, latch, 0.0, gain=0.72)
    stat = load_foley("fs_235431", 3.50 if v == 1 else 1.90, 0.42, semitones=2.0)
    if stat is not None:
        place(c, biquad_filter(stat, "bandpass", (800.0, 6200.0)), 0.03, gain=0.80)
    hum = np.tanh(2.4 * np.sin(2 * math.pi * (120.0 + v * 15.0) * t)) * np.exp(-t * 6.0)
    place(c, stereo_widen(hum.astype(np.float32), 650 + v, 0.32), 0.02, gain=0.65)
    return master_sts2(c, -31.8, -10.5, warm_lp_hz=8200.0, reverb_wet=0.14, reverb_room=0.35)


def make_event_stone_door(_: int) -> np.ndarray:
    dur = 1.15
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    door = load_foley("fs_578491", 5.85, 1.05, semitones=-1.5)
    if door is not None:
        place(c, biquad_filter(door, "lowpass", 3200.0), 0.0, gain=0.95)
    slide = load_foley("fs_530988", 0.10, 0.85, semitones=-2.5)
    if slide is not None:
        place(c, biquad_filter(slide, "lowpass", 2600.0), 0.12, gain=0.65)
    return master_sts2(c, -31.2, -10.0, warm_lp_hz=5200.0, reverb_wet=0.22, reverb_room=0.55)


def make_event_potion_gulp(v: int) -> np.ndarray:
    # Crisp glass vial clink + organic liquid drink pour (zero cartoon vocal sounds)
    dur = 0.58
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    clink = modal_hit(0.24, 1568.0 if v == 1 else 1760.0, [1.0, 2.38, 3.8], [0.08, 0.04, 0.02], [0.65, 0.30, 0.12], 660 + v)
    place(c, stereo_widen(clink, 663 + v, 0.22), 0.0, gain=0.78)
    pour = load_foley("fs_539823", 1.55 if v == 1 else 3.12, 0.44, semitones=1.0 + v * 1.2)
    if pour is not None:
        place(c, biquad_filter(pour, "bandpass", (280.0, 3200.0)), 0.07, gain=0.90)
    splash = load_foley("fs_50623", 1.72, 0.34, semitones=2.0)
    if splash is not None:
        place(c, biquad_filter(splash, "bandpass", (320.0, 3400.0)), 0.10, gain=0.58)
    return master_sts2(c, -32.2, -11.0, warm_lp_hz=7600.0, reverb_wet=0.12, reverb_room=0.32)


def make_event_fire_crackle(_: int) -> np.ndarray:
    dur = 0.68
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    t = np.arange(n, dtype=np.float32) / SR
    # Warm hearth ignition flare + ember crackle
    flare = band_noise(n, 580.0, 1.15, 671) * np.sin(np.minimum(1.0, t / 0.14) * math.pi * 0.5) * np.exp(-t * 3.8)
    place(c, stereo_widen(flare, 672, 0.34), 0.0, gain=0.80)
    steam = load_foley("fs_234782", 0.52, 0.55, semitones=-4.0)
    if steam is not None:
        place(c, biquad_filter(steam, "bandpass", (350.0, 4200.0)), 0.02, gain=0.68)
    rng = np.random.default_rng(673)
    for _ in range(9):
        off = rng.uniform(0.06, 0.55)
        pop = modal_hit(0.025, rng.uniform(1400.0, 3200.0), [1.0, 1.8], [0.006, 0.004], [0.7, 0.3], int(off * 1000))
        place(c, pop, off, gain=rng.uniform(0.25, 0.55), pan=rng.uniform(-0.5, 0.5))
    return master_sts2(c, -32.2, -11.0, warm_lp_hz=7600.0, reverb_wet=0.16, reverb_room=0.40)


# ---------------------------------------------------------------------------
# Manifest & Runner
# ---------------------------------------------------------------------------

RECIPES: list[tuple[str, int, Callable[[int], np.ndarray]]] = [
    # Group 1: Abyssal Inkmaw
    ("abyssal_inkmaw/inkmaw_tidal_crash", 2, make_inkmaw_tidal_crash),
    ("abyssal_inkmaw/inkmaw_undertow_slash", 2, make_inkmaw_undertow_slash),
    ("abyssal_inkmaw/inkmaw_pressure_pulse", 2, make_inkmaw_pressure_pulse),
    ("abyssal_inkmaw/inkmaw_summon_emerge", 2, make_inkmaw_summon_emerge),
    ("abyssal_inkmaw/inkmaw_ink_charge", 1, make_inkmaw_ink_charge),
    ("abyssal_inkmaw/inkmaw_ink_spray", 1, make_inkmaw_ink_spray),
    ("abyssal_inkmaw/inkmaw_phase2_roar", 1, make_inkmaw_phase2_roar),
    ("abyssal_inkmaw/inkmaw_tentacle_slam", 2, make_inkmaw_tentacle_slam),
    ("abyssal_inkmaw/inkmaw_tentacle_whip", 3, make_inkmaw_tentacle_whip),
    ("abyssal_inkmaw/inkmaw_tentacle_coil", 2, make_inkmaw_tentacle_coil),
    ("abyssal_inkmaw/inkmaw_tentacle_sever", 2, make_inkmaw_tentacle_sever),
    ("abyssal_inkmaw/inkmaw_ink_drench", 1, make_inkmaw_ink_drench),
    ("abyssal_inkmaw/inkmaw_ink_wash", 2, make_inkmaw_ink_wash),

    # Group 2: Minigames
    ("minigames/ui_click", 2, make_ui_click),
    ("minigames/plinko_tick", 2, make_plinko_tick),
    ("minigames/plinko_drop", 1, make_plinko_drop),
    ("minigames/plinko_peg", 3, make_plinko_peg),
    ("minigames/plinko_bumper", 2, make_plinko_bumper),
    ("minigames/clam_drop", 1, make_clam_drop),
    ("minigames/clam_clamp", 2, make_clam_clamp),
    ("minigames/clam_slip", 1, make_clam_slip),
    ("minigames/clam_winch", 1, make_clam_winch),
    ("minigames/bilge_probe", 2, make_bilge_probe),
    ("minigames/bilge_flood", 1, make_bilge_flood),
    ("minigames/bilge_flag", 2, make_bilge_flag),
    ("minigames/bilge_mine", 1, make_bilge_mine),
    ("minigames/loom_rune_step", 4, make_loom_rune_step),
    ("minigames/loom_undo", 1, make_loom_undo),
    ("minigames/loom_weave", 1, make_loom_weave),
    ("minigames/cauldron_countdown", 1, make_cauldron_countdown),
    ("minigames/cauldron_gong", 1, make_cauldron_gong),
    ("minigames/cauldron_grab", 2, make_cauldron_grab),
    ("minigames/cauldron_miss", 1, make_cauldron_miss),
    ("minigames/rps_pump", 2, make_rps_pump),
    ("minigames/rps_reveal", 1, make_rps_reveal),
    ("minigames/minigame_win", 2, make_minigame_win),
    ("minigames/minigame_lose", 1, make_minigame_lose),

    # Group 3: Boss Gaps
    ("bosses/tower_rotate", 2, make_tower_rotate),
    ("bosses/tower_whip_rotate", 1, make_tower_whip_rotate),
    ("bosses/tower_face_shatter", 1, make_tower_face_shatter),
    ("bosses/tower_bastion_bolt", 2, make_tower_bastion_bolt),
    ("bosses/tower_lament_wail", 2, make_tower_lament_wail),
    ("bosses/gravetide_goop", 2, make_gravetide_goop),
    ("bosses/gravetide_summon", 1, make_gravetide_summon),
    ("bosses/fogmog_heal", 1, make_fogmog_heal),
    ("bosses/bowlbug_disrupt", 1, make_bowlbug_disrupt),

    # Group 4: P2 Monsters & Powers
    ("monsters/crystal_shatter", 2, make_crystal_shatter),
    ("monsters/stone_crumble", 2, make_stone_crumble),
    ("monsters/myco_pulse", 2, make_myco_pulse),
    ("monsters/radio_signal", 2, make_radio_signal),
    ("monsters/shadow_whisper", 2, make_shadow_whisper),
    ("monsters/silk_weave", 2, make_silk_weave),
    ("monsters/water_jet", 2, make_water_jet),
    ("monsters/soul_hatch", 1, make_soul_hatch),

    # Group 5: Card Overlays & VFX
    ("vfx/card_ice_crack", 2, make_card_ice_crack),
    ("vfx/card_flame_snuff", 2, make_card_flame_snuff),
    ("vfx/card_ink_wash", 2, make_card_ink_wash),
    ("vfx/card_collision_impact", 1, make_card_collision_impact),

    # Group 6: Tactile Events
    ("events/event_bite_chomp", 2, make_event_bite_chomp),
    ("events/event_vending_clunk", 2, make_event_vending_clunk),
    ("events/event_anvil_stamp", 2, make_event_anvil_stamp),
    ("events/event_clock_chime", 2, make_event_clock_chime),
    ("events/event_coin_scale", 2, make_event_coin_scale),
    ("events/event_scissors_snip", 2, make_event_scissors_snip),
    ("events/event_electric_zap", 2, make_event_electric_zap),
    ("events/event_stone_door", 1, make_event_stone_door),
    ("events/event_potion_gulp", 2, make_event_potion_gulp),
    ("events/event_fire_crackle", 1, make_event_fire_crackle),
]


def main() -> int:
    foley_ok = DEFAULT_FOLEY_DIR.is_dir()
    print(f"Building STS2_Things SFX Library (CC0 foley dir={'FOUND' if foley_ok else 'FALLBACK_DSP'})...")
    report: dict[str, dict[str, float]] = {}
    total_files = 0
    for stem, count, fn in RECIPES:
        for idx in range(1, count + 1):
            rel = f"{stem}-{idx:02d}.wav"
            audio = fn(idx)
            metrics = write_wav_and_import(rel, audio)
            report[rel] = metrics
            total_files += 1

    # Sanity checks
    bad = [k for k, m in report.items() if m["peak_db"] > -3.0 or m["rms_db"] < -44.0 or m["rms_db"] > -24.0]
    out_json = ROOT / "build/style_audit/things_sfx_library_metrics.json"
    out_json.parent.mkdir(parents=True, exist_ok=True)
    out_json.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")

    print(f"Generated {total_files} SFX WAVs + .wav.import sidecars across {len(RECIPES)} families.")
    print(f"Metrics written to {out_json}")
    if bad:
        print("WARNING out-of-range clips:", bad)
        return 1
    print("THINGS_SFX_LIBRARY_BUILD_PASS")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
