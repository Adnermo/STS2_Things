#!/usr/bin/env python3
"""Procedural STS2-calibrated SFX builder for the Act 3 Armed Parallel Forest Train.

Generates 48 kHz PCM16 stereo WAV clips + Godot 4.5.1 QOA .wav.import sidecars under
STS2_Things/sfx/monsters/:
  - train_mg_shot-01..03.wav   : Vintage heavy automatic machine-gun shot (bolt clack + muzzle crack + brass casing ping)
  - train_car_wreck-01..02.wav : Carriage chain-explosion + tearing steel + brake screech
  - train_car_shift-01..02.wav : Steam throttle surge + iron coupler clank + turret lock-on ratchet
"""

from __future__ import annotations

import hashlib
import math
import os
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
SFX_ROOT = ROOT / "sfx"
SR = 48_000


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


def place(canvas: np.ndarray, clip: np.ndarray, offset_s: float, gain: float = 1.0, pan: float = 0.0) -> None:
    st = to_stereo(clip) * float(gain)
    if abs(pan) > 1e-4:
        angle = (float(np.clip(pan, -1.0, 1.0)) + 1.0) * math.pi * 0.25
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


def fft_band(x: np.ndarray, lo_hz: float, hi_hz: float, slope: float = 2.0) -> np.ndarray:
    st = to_stereo(x)
    n = len(st)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    w = np.ones_like(freqs, dtype=np.float64)
    if lo_hz > 1.0:
        w *= 1.0 / (1.0 + (lo_hz / np.maximum(freqs, 1e-3)) ** (2.0 * slope))
    if hi_hz < SR * 0.49:
        w *= 1.0 / (1.0 + (freqs / max(hi_hz, 1.0)) ** (2.0 * slope))
    w[0] = 0.0
    out = np.zeros_like(st)
    for ch in range(2):
        spec = np.fft.rfft(st[:, ch])
        out[:, ch] = np.fft.irfft(spec * w, n=n).astype(np.float32)
    return out


def fade_edges(x: np.ndarray, fade_in_s: float = 0.002, fade_out_s: float = 0.020) -> np.ndarray:
    st = to_stereo(x).copy()
    n = len(st)
    fi = min(n // 4, int(round(fade_in_s * SR)))
    fo = min(n // 2, int(round(fade_out_s * SR)))
    if fi > 1:
        st[:fi] *= np.linspace(0.0, 1.0, fi, dtype=np.float32)[:, None]
    if fo > 1:
        st[-fo:] *= np.linspace(1.0, 0.0, fo, dtype=np.float32)[:, None]
    return st


def modal_ring(
    dur_s: float,
    base_hz: float,
    ratios: list[float],
    decays: list[float],
    amps: list[float],
    seed: int,
    pitch_drop: float = 0.0,
) -> np.ndarray:
    n = max(32, int(round(dur_s * SR)))
    t = np.arange(n, dtype=np.float64) / SR
    rng = np.random.default_rng(seed)
    out = np.zeros(n, dtype=np.float64)
    for r, d, a in zip(ratios, decays, amps):
        f = base_hz * r * rng.uniform(0.99, 1.01)
        if pitch_drop != 0.0:
            fc = f * (1.0 + pitch_drop * np.exp(-t * 32.0))
            ph = 2.0 * math.pi * np.cumsum(fc) / SR + rng.uniform(0.0, 2.0 * math.pi)
        else:
            ph = 2.0 * math.pi * f * t + rng.uniform(0.0, 2.0 * math.pi)
        out += a * np.sin(ph) * np.exp(-t / max(0.004, d))
    atk = min(n, int(0.002 * SR))
    if atk > 1:
        out[:atk] *= np.linspace(0.0, 1.0, atk)
    return out.astype(np.float32)


def simple_room_tail(st: np.ndarray, wet: float = 0.14, seed: int = 11) -> np.ndarray:
    if wet <= 1e-4:
        return st
    rng = np.random.default_rng(seed)
    out = st.copy()
    taps = [(0.017, 0.34, -0.35), (0.029, 0.28, 0.42), (0.047, 0.22, -0.25), (0.071, 0.16, 0.30), (0.103, 0.10, -0.15)]
    for delay_s, amp, pan in taps:
        d = int(round(delay_s * SR))
        if d >= len(st):
            continue
        delayed = np.zeros_like(st)
        delayed[d:] = st[:-d] * float(amp * rng.uniform(0.92, 1.08))
        delayed = fft_band(delayed, 140.0, 4600.0, slope=1.5)
        place(out, delayed, 0.0, gain=wet, pan=pan)
    return out


def master_sts2(
    audio: np.ndarray,
    target_rms_dbfs: float,
    peak_dbfs: float = -6.5,
    hp_hz: float = 38.0,
    lp_hz: float = 8400.0,
    reverb_wet: float = 0.12,
    fade_in_s: float = 0.002,
    fade_out_s: float = 0.025,
    seed: int = 1,
) -> np.ndarray:
    st = to_stereo(np.nan_to_num(audio))
    st -= np.mean(st, axis=0, keepdims=True)
    st = fft_band(st, hp_hz, lp_hz, slope=2.0)
    st = simple_room_tail(st, wet=reverb_wet, seed=seed)
    st = fade_edges(st, fade_in_s, fade_out_s)
    st -= np.mean(st, axis=0, keepdims=True)

    mono = st.mean(axis=1)
    peak_raw = float(np.max(np.abs(st)))
    if peak_raw <= 1e-8:
        return st
    active = np.abs(mono) > peak_raw * 0.04
    cur_rms = rms_val(st[active]) if np.count_nonzero(active) > int(0.012 * SR) else rms_val(st)
    full_rms = rms_val(st)
    eff_rms = 0.65 * full_rms + 0.35 * cur_rms
    if eff_rms > 1e-9:
        st *= (10.0 ** (target_rms_dbfs / 20.0)) / eff_rms

    ceiling = 10.0 ** (peak_dbfs / 20.0)
    pk = float(np.max(np.abs(st)))
    if pk > ceiling:
        st = np.tanh(st / (ceiling * 1.15)) * (ceiling * 1.15)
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

    imp_path = Path(str(out_path) + ".import")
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


def make_train_mg_shot(variant: int) -> np.ndarray:
    """Crisp vintage heavy machine-gun round: punchy transient crack + breech thump + bolt clack + brass ping."""
    dur = 0.25
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    rng = np.random.default_rng(7100 + variant * 97)
    t = np.arange(n, dtype=np.float32) / SR

    # 1. Sharp gunpowder muzzle crack (shaped broad noise burst)
    crack_n = int(0.095 * SR)
    ct = np.arange(crack_n, dtype=np.float32) / SR
    crack_env = np.exp(-ct / 0.012) * 0.85 + np.exp(-ct / 0.036) * 0.35
    crack_env[: int(0.0012 * SR)] *= np.linspace(0.0, 1.0, int(0.0012 * SR), dtype=np.float32)
    crack = fft_band(rng.normal(0.0, 1.0, (crack_n, 2)).astype(np.float32), 620.0, 6800.0, slope=1.6) * crack_env[:, None]
    place(c, np.tanh(crack * 2.2), 0.0, gain=0.95, pan=rng.uniform(-0.12, 0.12))

    # 2. Heavy receiver punch (rapid downward pitch thump 240 -> 62 Hz)
    thump_n = int(0.070 * SR)
    tt = np.arange(thump_n, dtype=np.float64) / SR
    f_curve = 62.0 + (185.0 + variant * 12.0) * np.exp(-tt * 65.0)
    thump = np.sin(2.0 * math.pi * np.cumsum(f_curve) / SR) * np.exp(-tt / 0.022)
    place(c, thump.astype(np.float32), 0.0, gain=1.05, pan=0.0)

    # 3. Mechanical iron bolt cycle click (~26 ms after shot)
    bolt = modal_ring(
        0.055,
        880.0 + variant * 35.0,
        [1.0, 1.62, 2.48, 3.7],
        [0.016, 0.012, 0.009, 0.006],
        [0.65, 0.48, 0.35, 0.22],
        seed=7200 + variant,
        pitch_drop=0.14,
    )
    place(c, bolt, 0.024, gain=0.52, pan=0.18)

    # 4. Ejected brass casing subtle metallic ping (~65 ms tail)
    casing = modal_ring(
        0.14,
        3450.0 + variant * 110.0,
        [1.0, 1.43, 2.17],
        [0.042, 0.030, 0.020],
        [0.32, 0.24, 0.14],
        seed=7300 + variant,
    )
    place(c, casing, 0.062 + variant * 0.006, gain=0.22, pan=rng.uniform(-0.4, 0.4))

    # 5. Subtle forest echo tail
    tail_n = int(0.18 * SR)
    tail_t = np.arange(tail_n, dtype=np.float32) / SR
    tail = fft_band(rng.normal(0.0, 1.0, (tail_n, 2)).astype(np.float32), 280.0, 2100.0, slope=1.5)
    tail *= np.exp(-tail_t / 0.055)[:, None]
    place(c, tail, 0.018, gain=0.26, pan=0.0)

    _ = t
    return master_sts2(c, target_rms_dbfs=-29.0, peak_dbfs=-6.2, hp_hz=45.0, lp_hz=8200.0, reverb_wet=0.14, seed=700 + variant)


def make_train_car_wreck(variant: int) -> np.ndarray:
    """Chain-explosion + tearing steel hull + turret blow-off + screeching iron brake crash."""
    dur = 1.42
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    rng = np.random.default_rng(8100 + variant * 131)

    # 1. Three staggered detonation booms (0.00s, 0.16s, 0.36s)
    booms = [(0.0, 1.0, 0.0, 130.0), (0.16, 0.82, -0.28, 108.0), (0.35, 0.90, 0.24, 96.0)]
    for bi, (t0, g, pan, f0) in enumerate(booms):
        bn = int(0.55 * SR)
        bt = np.arange(bn, dtype=np.float64) / SR
        fc = 34.0 + f0 * np.exp(-bt * 18.0)
        sub = np.sin(2.0 * math.pi * np.cumsum(fc) / SR) * np.exp(-bt / 0.16)
        roar = fft_band(rng.normal(0.0, 1.0, (bn, 2)).astype(np.float32), 70.0, 2400.0, slope=1.5)
        roar_env = (np.exp(-bt / 0.045) * 0.9 + np.exp(-bt / 0.22) * 0.55).astype(np.float32)
        roar_env[: int(0.004 * SR)] *= np.linspace(0.0, 1.0, int(0.004 * SR), dtype=np.float32)
        place(c, sub.astype(np.float32), t0, gain=0.95 * g, pan=pan)
        place(c, np.tanh(roar * roar_env[:, None] * 1.9), t0, gain=0.78 * g, pan=pan)

        # Heavy iron plate buckle clang at each explosion
        plate = modal_ring(
            0.38,
            195.0 + bi * 42.0 + variant * 15.0,
            [1.0, 1.54, 2.31, 3.18, 4.65],
            [0.24, 0.18, 0.12, 0.08, 0.05],
            [0.75, 0.52, 0.42, 0.28, 0.18],
            seed=8200 + variant * 10 + bi,
            pitch_drop=0.22,
        )
        place(c, plate, t0 + 0.008, gain=0.58 * g, pan=-pan)

    # 2. Screeching metallic wheel/rail grind + collapsing debris rain
    grind_n = int(0.75 * SR)
    gt = np.arange(grind_n, dtype=np.float64) / SR
    grind_f = 1280.0 - 460.0 * (gt / 0.75) + 85.0 * np.sin(2.0 * math.pi * 17.0 * gt)
    grind = np.sin(2.0 * math.pi * np.cumsum(grind_f) / SR) * 0.4 + np.sin(2.0 * math.pi * np.cumsum(grind_f * 1.49) / SR) * 0.25
    grind_env = np.sin(np.linspace(0.0, math.pi, grind_n, dtype=np.float64)) ** 1.4
    grind_s = fft_band((grind * grind_env).astype(np.float32), 680.0, 3400.0, slope=1.8)
    place(c, grind_s, 0.24, gain=0.26, pan=0.15)

    # 3. Falling metallic shards / shrapnel clatter
    for si in range(9):
        off = float(rng.uniform(0.28, 1.12))
        shard = modal_ring(
            0.12,
            float(rng.uniform(900.0, 2900.0)),
            [1.0, 1.71, 2.63],
            [0.04, 0.025, 0.015],
            [0.5, 0.35, 0.2],
            seed=8400 + variant * 20 + si,
        )
        place(c, shard, off, gain=float(rng.uniform(0.16, 0.36)), pan=float(rng.uniform(-0.65, 0.65)))

    return master_sts2(c, target_rms_dbfs=-29.5, peak_dbfs=-5.8, hp_hz=32.0, lp_hz=7600.0, reverb_wet=0.18, seed=800 + variant)


def make_train_car_shift(variant: int) -> np.ndarray:
    """Steam hiss surge + heavy coupler clank + turret lock-on mechanical ratchet."""
    dur = 0.78
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    rng = np.random.default_rng(9100 + variant * 73)

    # 1. Pressurized steam brake release whoosh
    sn = int(0.46 * SR)
    st_t = np.arange(sn, dtype=np.float32) / SR
    steam = fft_band(rng.normal(0.0, 1.0, (sn, 2)).astype(np.float32), 950.0, 5400.0, slope=1.4)
    steam_env = (np.maximum(0.0, np.sin(np.linspace(0.0, math.pi, sn, dtype=np.float32))) ** 1.1) * np.exp(-st_t * 2.2)
    place(c, steam * steam_env[:, None], 0.0, gain=0.58, pan=-0.22)

    # 2. Heavy iron coupler clunk (double rail-joint clack)
    for ci, t0 in enumerate([0.14, 0.28]):
        clunk = modal_ring(
            0.14,
            165.0 + ci * 28.0 + variant * 8.0,
            [1.0, 1.85, 3.12],
            [0.055, 0.032, 0.018],
            [0.85, 0.52, 0.30],
            seed=9200 + variant * 10 + ci,
            pitch_drop=0.16,
        )
        place(c, clunk, t0, gain=0.72, pan=0.05)

    # 3. Automatic machine-gun turret mechanical ratchet lock-on (3 crisp brass clicks)
    for ri in range(3):
        t0 = 0.42 + ri * 0.072
        click = modal_ring(
            0.065,
            1420.0 + ri * 210.0,
            [1.0, 1.52, 2.38],
            [0.018, 0.012, 0.008],
            [0.65, 0.42, 0.25],
            seed=9300 + variant * 10 + ri,
        )
        place(c, click, t0, gain=0.45 + ri * 0.08, pan=0.12)

    return master_sts2(c, target_rms_dbfs=-31.5, peak_dbfs=-7.2, hp_hz=42.0, lp_hz=7800.0, reverb_wet=0.12, seed=900 + variant)


def make_train_turret_aim(variant: int) -> np.ndarray:
    """Clockwork brass gear slew whir + crisp metallic elevation detent lock-on."""
    dur = 0.28
    n = int(dur * SR)
    c = np.zeros((n, 2), dtype=np.float32)
    rng = np.random.default_rng(9600 + variant * 59)

    # 1. Smoothly rising vintage brass clockwork servo/gear whir (0.00s..0.19s)
    wn = int(0.20 * SR)
    wt = np.arange(wn, dtype=np.float64) / SR
    f_whir = (230.0 + variant * 22.0) + 175.0 * (wt / 0.20) ** 0.85
    whir = (
        np.sin(2.0 * math.pi * np.cumsum(f_whir) / SR) * 0.42
        + np.sin(2.0 * math.pi * np.cumsum(f_whir * 2.02) / SR) * 0.24
        + np.sin(2.0 * math.pi * np.cumsum(f_whir * 3.04) / SR) * 0.14
    )
    whir_env = np.maximum(0.0, np.sin(np.linspace(0.0, math.pi, wn, dtype=np.float64))) ** 0.9
    whir_s = fft_band((whir * whir_env).astype(np.float32), 260.0, 4200.0, slope=1.5)
    place(c, whir_s, 0.0, gain=0.40, pan=-0.08)

    # 2. Rapid brass ratchet gear teeth clicks while barrel slews down onto player
    for ti in range(4):
        t0 = 0.024 + ti * 0.036
        tick = modal_ring(
            0.035,
            1320.0 + ti * 165.0 + variant * 65.0,
            [1.0, 1.62, 2.48],
            [0.011, 0.007, 0.005],
            [0.72, 0.45, 0.24],
            seed=9700 + variant * 10 + ti,
        )
        place(c, tick, t0, gain=0.42 + ti * 0.05, pan=-0.04 + ti * 0.03)

    # 3. Decisive heavy steel trunnion lock-on detent *CLACK* at 0.175s
    lock = modal_ring(
        0.09,
        520.0 + variant * 35.0,
        [1.0, 1.94, 3.25, 4.82],
        [0.026, 0.017, 0.011, 0.007],
        [0.92, 0.60, 0.36, 0.18],
        seed=9800 + variant,
        pitch_drop=0.14,
    )
    place(c, lock, 0.175, gain=0.78, pan=0.04)

    return master_sts2(c, target_rms_dbfs=-31.8, peak_dbfs=-7.8, hp_hz=85.0, lp_hz=8200.0, reverb_wet=0.08, seed=960 + variant)


def main() -> int:
    recipes = [
        ("monsters/train_mg_shot", 3, make_train_mg_shot),
        ("monsters/train_car_wreck", 2, make_train_car_wreck),
        ("monsters/train_car_shift", 2, make_train_car_shift),
        ("monsters/train_turret_aim", 2, make_train_turret_aim),
    ]
    bad = []
    for stem, count, fn in recipes:
        for i in range(1, count + 1):
            rel = f"{stem}-{i:02d}.wav"
            metrics = write_wav_and_import(rel, fn(i))
            print(f"  wrote {rel}: dur={metrics['dur']}s rms={metrics['rms_db']}dB peak={metrics['peak_db']}dB")
            if metrics["peak_db"] > -3.0 or metrics["rms_db"] < -44.0 or metrics["rms_db"] > -24.0:
                bad.append((rel, metrics))
    if bad:
        print("OUT OF RANGE:", bad)
        return 1
    print("PARALLEL_TRAIN_SFX_BUILD_PASS")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
