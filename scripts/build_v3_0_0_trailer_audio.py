#!/usr/bin/env python3
"""
STS2_Things v3.0.0 Epic Release Trailer — Deterministic Audio Mixer & Two-Pass Loudnorm Master.

Produces:
  - <out_dir>/v3_trailer_audio_raw_f32.wav   (48 kHz stereo float32 pre-loudnorm bus)
  - <out_dir>/v3_trailer_audio_master.wav    (48 kHz stereo 24-bit PCM, -14.0 LUFS-I, <= -1.0 dBTP)
  - <out_dir>/v3_trailer_audio_preview.mp3   (320 kbps audition preview)

All sources are shipped STS2_Things repo assets (music/depths/depths_a1_explore.wav,
source_assets/music/abyssal_inkmaw/abyssal_inkmaw_boss_master.wav [unlooped decay tail of shipped
abyssal_inkmaw_boss_theme.wav], and sfx/**). Zero unshipped Act 3 boss BGM is used.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import re
import subprocess
import sys
from pathlib import Path

import numpy as np
from scipy.signal import butter, sosfiltfilt

SR = 48000
CHANNELS = 2
DURATION_SEC = 120.0
TOTAL_SAMPLES = int(round(DURATION_SEC * SR))  # 5,760,000 exact samples
INKMAW_OFFSET_SEC = 14.118 - 10.500  # 3.618s (maps inkmaw bar 6 drop 14.118s -> video 10.500s)


def db_to_lin(db: float) -> float:
    return 10.0 ** (db / 20.0)


def decode_audio_f64(path: Path, sr: int = SR) -> np.ndarray:
    """Decode any audio file via ffmpeg to (N, 2) float64 in [-1, 1] at sr Hz."""
    if not path.is_file():
        raise FileNotFoundError(f"Missing audio source: {path}")
    cmd = [
        "ffmpeg", "-v", "error", "-i", str(path),
        "-ac", "2", "-ar", str(sr),
        "-f", "f64le", "-acodec", "pcm_f64le", "pipe:1",
    ]
    res = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.PIPE, check=True)
    arr = np.frombuffer(res.stdout, dtype=np.float64).reshape(-1, 2).copy()
    assert not np.isnan(arr).any(), f"NaN decoded from {path}"
    return arr


def highpass(arr: np.ndarray, cutoff_hz: float, order: int = 2) -> np.ndarray:
    if len(arr) < 64:
        return arr
    sos = butter(order, cutoff_hz / (SR * 0.5), btype="highpass", output="sos")
    return sosfiltfilt(sos, arr, axis=0)


def lowpass(arr: np.ndarray, cutoff_hz: float, order: int = 2) -> np.ndarray:
    if len(arr) < 64:
        return arr
    sos = butter(order, cutoff_hz / (SR * 0.5), btype="lowpass", output="sos")
    return sosfiltfilt(sos, arr, axis=0)


def cosine_fade_in(n: int, power: float = 1.0) -> np.ndarray:
    if n <= 0:
        return np.empty(0, dtype=np.float64)
    t = np.linspace(0.0, math.pi * 0.5, n, dtype=np.float64)
    return np.maximum(0.0, np.sin(t)) ** power


def cosine_fade_out(n: int, power: float = 1.0) -> np.ndarray:
    if n <= 0:
        return np.empty(0, dtype=np.float64)
    t = np.linspace(0.0, math.pi * 0.5, n, dtype=np.float64)
    return np.maximum(0.0, np.cos(t)) ** power


def apply_pan(arr: np.ndarray, pan: float) -> np.ndarray:
    """Equal-power stereo balance adjustment: pan in [-1.0 (L), +1.0 (R)]."""
    if abs(pan) < 1e-4:
        return arr
    angle = (pan + 1.0) * math.pi * 0.25
    l_gain = math.cos(angle) * math.sqrt(2.0)
    r_gain = math.sin(angle) * math.sqrt(2.0)
    out = arr.copy()
    out[:, 0] *= l_gain
    out[:, 1] *= r_gain
    return out


def mix_into(bus: np.ndarray, clip: np.ndarray, start_sec: float, gain_db: float,
             fade_in_sec: float = 0.004, fade_out_sec: float = 0.03,
             pan: float = 0.0, max_dur_sec: float | None = None,
             hpf_hz: float | None = None, lpf_hz: float | None = None,
             fade_in_pow: float = 1.0, fade_out_pow: float = 1.2) -> None:
    c = clip.copy()
    if max_dur_sec is not None:
        c = c[: int(round(max_dur_sec * SR))]
    if len(c) == 0:
        return
    if hpf_hz is not None:
        c = highpass(c, hpf_hz)
    if lpf_hz is not None:
        c = lowpass(c, lpf_hz)
    fi = min(len(c), int(round(fade_in_sec * SR)))
    fo = min(len(c), int(round(fade_out_sec * SR)))
    if fi > 0:
        c[:fi] *= cosine_fade_in(fi, fade_in_pow)[:, None]
    if fo > 0:
        c[-fo:] *= cosine_fade_out(fo, fade_out_pow)[:, None]
    c = apply_pan(c, pan) * db_to_lin(gain_db)

    s0 = int(round(start_sec * SR))
    if s0 < 0:
        c = c[-s0:]
        s0 = 0
    if s0 >= len(bus) or len(c) == 0:
        return
    n = min(len(c), len(bus) - s0)
    bus[s0 : s0 + n] += c[:n]


def apply_envelope_dip(bus: np.ndarray, t_start: float, t_hold_start: float,
                       t_hold_end: float, t_end: float, dip_db: float) -> None:
    """Smooth dramatic ducking dip on the music bus (e.g., before camera shutter snap)."""
    s0 = max(0, int(round(t_start * SR)))
    s1 = max(s0, int(round(t_hold_start * SR)))
    s2 = max(s1, int(round(t_hold_end * SR)))
    s3 = min(len(bus), max(s2, int(round(t_end * SR))))
    low = db_to_lin(dip_db)
    if s1 > s0:
        env = low + (1.0 - low) * cosine_fade_out(s1 - s0, 1.2)
        bus[s0:s1] *= env[:, None]
    if s2 > s1:
        bus[s1:s2] *= low
    if s3 > s2:
        env = low + (1.0 - low) * cosine_fade_in(s3 - s2, 0.8)
        bus[s2:s3] *= env[:, None]


def write_wav_f32(path: Path, arr: np.ndarray) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    f32 = arr.astype(np.float32)
    cmd = [
        "ffmpeg", "-y", "-v", "error",
        "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "pipe:0",
        "-c:a", "pcm_f32le", str(path),
    ]
    subprocess.run(cmd, input=f32.tobytes(), check=True)


def run_two_pass_loudnorm(raw_wav: Path, master_wav: Path, target_i: float = -14.0,
                          target_tp: float = -1.0, target_lra: float = 11.0) -> dict:
    # Pass 1: measure
    cmd1 = [
        "ffmpeg", "-v", "info", "-i", str(raw_wav),
        "-af", f"loudnorm=I={target_i}:TP={target_tp}:LRA={target_lra}:print_format=json",
        "-f", "null", "-",
    ]
    r1 = subprocess.run(cmd1, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, check=True)
    m = re.search(r"\{[^{}]*\"input_i\"[^{}]*\}", r1.stderr, re.S)
    if not m:
        raise RuntimeError(f"Could not parse loudnorm pass 1 JSON:\n{r1.stderr[-1000:]}")
    stats = json.loads(m.group(0))

    # Pass 2: linear mode preferred
    af = (
        f"loudnorm=I={target_i}:TP={target_tp}:LRA={target_lra}:"
        f"measured_I={stats['input_i']}:measured_LRA={stats['input_lra']}:"
        f"measured_TP={stats['input_tp']}:measured_thresh={stats['input_thresh']}:"
        f"offset={stats['target_offset']}:linear=true:print_format=json,"
        f"apad=whole_dur={DURATION_SEC},atrim=0:{DURATION_SEC}"
    )
    cmd2 = [
        "ffmpeg", "-y", "-v", "info", "-i", str(raw_wav),
        "-af", af, "-ar", str(SR), "-ac", "2", "-c:a", "pcm_s24le", str(master_wav),
    ]
    r2 = subprocess.run(cmd2, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, check=True)
    m2 = re.search(r"\{[^{}]*\"output_i\"[^{}]*\}", r2.stderr, re.S)
    out_stats = json.loads(m2.group(0)) if m2 else {}
    return {"pass1": stats, "pass2": out_stats}


def measure_ebur128(wav_path: Path) -> str:
    cmd = [
        "ffmpeg", "-v", "info", "-i", str(wav_path),
        "-af", "ebur128=peak=true", "-f", "null", "-",
    ]
    r = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, check=True)
    idx = r.stderr.rfind("Summary:")
    return r.stderr[idx:].strip() if idx != -1 else r.stderr[-500:]


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--repo", default=r"d:\Things\Things-Workspace\STS2_Things")
    ap.add_argument("--out-dir", default=r"d:\Things\Things-Workspace\STS2_Things\build\trailer")
    args = ap.parse_args()

    repo = Path(args.repo)
    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    music_bus = np.zeros((TOTAL_SAMPLES, CHANNELS), dtype=np.float64)
    sfx_bus = np.zeros((TOTAL_SAMPLES, CHANNELS), dtype=np.float64)

    # 1. Cold Open Bed: depths_a1_explore.wav (0.00s -> 10.75s)
    # Lonely woodwind & pizzicato resonance over cloud sea + moonlit coastal station
    depths_exp = decode_audio_f64(repo / "music/depths/depths_a1_explore.wav")
    mix_into(
        music_bus, depths_exp,
        start_sec=0.0, gain_db=+3.0,
        fade_in_sec=1.35, fade_out_sec=2.65,
        max_dur_sec=10.75, hpf_hz=32.0, lpf_hz=15500.0,
        fade_in_pow=1.3, fade_out_pow=1.5,
    )

    # 2. Main Symphonic Arc: abyssal_inkmaw_boss_master.wav (100% UNCUT from src=10.60s -> 123.20s)
    # Aligned so Bar 6 orchestral boom (src=14.118s) hits EXACTLY at video 10.500s!
    # Final crescendo peaks ~112.4..113.8s, drops out at 113.90s, stinger boom at 116.21s, tail to 119.58s.
    inkmaw = decode_audio_f64(repo / "source_assets/music/abyssal_inkmaw/abyssal_inkmaw_boss_master.wav")
    src_start = 10.60
    vid_start = src_start - INKMAW_OFFSET_SEC  # 6.982s
    ink_slice = inkmaw[int(round(src_start * SR)) :]
    mix_into(
        music_bus, ink_slice,
        start_sec=vid_start, gain_db=-4.2,
        fade_in_sec=3.35, fade_out_sec=1.45,
        max_dur_sec=DURATION_SEC - vid_start,
        hpf_hz=26.0,
        fade_in_pow=1.8, fade_out_pow=1.6,
    )

    # Subtle dramatic breath dips on music bus right before signature hero reveals:
    # (a) Pre-Title tension catch (10.22s -> 10.48s)
    apply_envelope_dip(music_bus, 10.12, 10.28, 10.42, 10.50, dip_db=-4.0)
    # (b) Pre-Beast of Realism 6-blade documentary shutter snap (64.58s -> 64.93s) — goosebumps!
    apply_envelope_dip(music_bus, 64.48, 64.64, 64.86, 64.94, dip_db=-8.5)
    # (c) Pre-Boss II Sun & Moon gong slam (74.92s -> 75.18s)
    apply_envelope_dip(music_bus, 74.82, 74.98, 75.10, 75.18, dip_db=-3.5)

    # 3. Layered Native Repo SFX Accents (tucked respectfully beneath orchestra so transients punch cleanly)
    sfx_cache: dict[str, np.ndarray] = {}

    def sfx(rel: str) -> np.ndarray:
        if rel not in sfx_cache:
            p = Path(rel) if os.path.isabs(rel) else (repo / rel)
            sfx_cache[rel] = decode_audio_f64(p)
        return sfx_cache[rel]

    v_sfx = r"d:\Things\Things-Workspace\promo_v2\assets\audio\sfx"

    # (start_sec, rel_path, gain_db, pan, hpf, lpf, max_dur, fade_in, fade_out)
    cues = [
        # Cold Open tension heartbeats + massive rising summon swell into 10.50s Title Slam
        (7.45,  "sfx/the_legacy/HeartBeat_1.ogg",                 -11.5,  0.00,  28,  1800, 1.30, 0.02, 0.15),
        (8.98,  "sfx/the_legacy/HeartBeat_1.ogg",                 -10.0,  0.00,  28,  2000, 1.25, 0.02, 0.15),
        (4.85,  "sfx/origin_fogmog/origin_fogmog_summon-01.wav",  -14.5,  0.00,  45,  6000, 5.75, 2.80, 0.25),

        # 10.50s ACT II: Title Slam (STS2_Things v3.0.0) + vanilla logo_echo
        (10.49, "sfx/minigames/cauldron_gong-01.wav",              -8.2,  0.00,  60, 12000, None, 0.002, 0.25),
        (10.48, "sfx/cave_god/toss_impact.mp3",                   -11.0,  0.00,  32,  4500, 1.80, 0.003, 0.35),
        (10.52, f"{v_sfx}\\logo_echo.wav",                        -12.5,  0.00,  90, 13000, 2.80, 0.005, 0.40),

        # 15.20s ACT III-A: Act 3 Dual-Route Map scroll reveal (vanilla map_open!)
        (15.18, "sfx/events/event_stone_door-01.wav",             -12.5, -0.10,  55,  7000, None, 0.01, 0.18),
        (15.22, f"{v_sfx}\\map_open.wav",                          -9.5,  0.00, 140, 13000, 1.20, 0.003, 0.15),

        # 21.09s ACT III-B: Coastal Express train intact -> ruined
        (21.08, "sfx/monsters/train_car_shift-01.wav",            -11.0,  0.12,  80,  9000, None, 0.005, 0.12),

        # 25.79s ACT IV: Arched Corridor & Infinite Library
        (25.78, "sfx/minigames/rps_reveal-01.wav",                -12.5,  0.00, 180, 12000, None, 0.003, 0.08),
        (28.14, "sfx/abyssal_inkmaw/inkmaw_ink_wash-01.wav",      -12.5,  0.15,  90,  9500, None, 0.005, 0.12),
        (32.87, "sfx/origin_fogmog/origin_fogmog_attack-01.wav",  -14.5, -0.08,  60,  5500, 1.40, 0.01, 0.25),
        (35.22, "sfx/minigames/loom_weave-01.wav",                -11.8,  0.00, 160, 13000, None, 0.005, 0.18),

        # 37.58s ACT V: Coastal Railway Elites & Corsair Galleon
        (37.57, "sfx/monsters/train_car_shift-01.wav",            -10.5, -0.12,  75,  9500, None, 0.005, 0.10),
        (39.92, "sfx/minigames/plinko_tick-01.wav",               -13.5,  0.10, 300, 12000, None, 0.002, 0.04),
        (42.87, "sfx/minigames/bilge_mine-01.wav",                -10.5,  0.08,  42,  7500, None, 0.003, 0.20),
        (46.97, "sfx/monsters/train_car_wreck-01.wav",             -9.8,  0.00,  45,  8500, None, 0.003, 0.22),
        (48.15, "sfx/monsters/train_mg_shot-01.wav",              -14.0,  0.22, 160, 10000, None, 0.002, 0.05),
        (48.45, "sfx/monsters/train_mg_shot-01.wav",              -14.0, -0.20, 160, 10000, None, 0.002, 0.05),

        # 51.73s Overgrowth & Depths reworks bridge
        (51.72, "sfx/minigames/loom_rune_step-01.wav",            -13.0,  0.00, 180, 12000, None, 0.003, 0.10),

        # 53.78s ACT VI: BOSS I — Beast of Imagination
        (53.77, "sfx/minigames/cauldron_gong-01.wav",              -8.5,  0.00,  60, 12000, None, 0.002, 0.25),
        (53.85, "sfx/abyssal_inkmaw/inkmaw_ink_drench-01.wav",    -12.2,  0.00,  90,  9000, None, 0.01, 0.16),
        # 61.08s ASCII CRT World Burst!
        (61.07, "sfx/events/event_electric_zap-01.wav",            -9.5,  0.00, 180, 14000, None, 0.002, 0.08),
        # 64.93s BEAST OF REALISM — 6-blade Documentary Shutter Snap!
        (64.84, "sfx/events/event_scissors_snip-01.wav",           -5.8,  0.00, 220, 15000, None, 0.001, 0.05),
        (64.92, "sfx/cave_god/toss_impact.mp3",                    -8.2,  0.00,  30,  4200, 1.90, 0.002, 0.40),
        # 70.23s Live Card Afflictions (Deconstructed -> Encoded -> Smoldering)
        (70.22, "sfx/events/event_scissors_snip-02.wav",           -9.5, -0.15, 220, 14000, None, 0.001, 0.05),
        (71.88, "sfx/events/event_electric_zap-02.wav",           -10.5,  0.15, 200, 14000, None, 0.002, 0.06),
        (73.48, f"{v_sfx}\\card_transform.wav",                   -11.5,  0.00, 160, 13000, 0.90, 0.004, 0.14),

        # 75.18s ACT VII: BOSS II — Sun & Moon -> Solunar
        (75.17, "sfx/minigames/cauldron_gong-01.wav",              -7.8,  0.00,  60, 12000, None, 0.002, 0.28),
        (77.52, "sfx/minigames/bilge_flood-01.wav",               -10.2,  0.00,  65,  8500, None, 0.01, 0.16),
        (82.22, "sfx/cave_god/toss_impact.mp3",                    -8.5,  0.00,  30,  4800, 2.00, 0.002, 0.40),
        (82.30, "sfx/cave_god/anger_roar.mp3",                    -16.0,  0.00,  80,  3800, 1.40, 0.05, 0.35),

        # 88.73s -> 95.18s ACT VIII-A: DEDICATED POTION DROP, BOUNCE, WAVE CASCADE & TOOLTIP!
        # Hero single bottle landing thud + glass clink at 89.07s (tl=0.34s) & mini bounce 89.40s
        (89.07, f"{v_sfx}\\relic_heavy.wav",                       -5.2,  0.00,  70, 12000, 0.65, 0.001, 0.12),
        (89.08, f"{v_sfx}\\bell_tingsha.wav",                      -7.2,  0.00, 450, 15000, 0.85, 0.001, 0.18),
        (89.40, f"{v_sfx}\\gold_1.wav",                            -9.0,  0.00, 400, 15000, 0.35, 0.001, 0.08),
        # Wave-pattern cascade drop of 28 more mod potions (89.95s -> 91.25s) panning gently outward!
        (89.98, f"{v_sfx}\\epoch_click.wav",                       -8.8, -0.25, 240, 14000, 0.25, 0.001, 0.05),
        (90.14, f"{v_sfx}\\gold_1.wav",                            -9.2,  0.25, 320, 14000, 0.25, 0.001, 0.05),
        (90.30, f"{v_sfx}\\epoch_click.wav",                       -8.6, -0.45, 240, 14000, 0.25, 0.001, 0.05),
        (90.46, f"{v_sfx}\\gold_1.wav",                            -9.0,  0.45, 320, 14000, 0.25, 0.001, 0.05),
        (90.62, f"{v_sfx}\\gold_many.wav",                         -7.2,  0.00, 300, 14000, 0.90, 0.01, 0.18),
        (90.96, f"{v_sfx}\\relic_activate.wav",                    -8.2,  0.00, 220, 14000, 0.70, 0.003, 0.15),
        # Tooltip spotlight transitions (92.13s -> Tetra-Core Plasma, 93.65s -> Prism Phial)
        (92.13, f"{v_sfx}\\ui_hover.wav",                          -7.4,  0.15, 250, 14000, 0.30, 0.001, 0.06),
        (93.65, f"{v_sfx}\\ui_hover.wav",                          -7.4, -0.15, 250, 14000, 0.30, 0.001, 0.06),

        # 95.18s ACT VIII-B: 23 New Relics (vanilla relic_magical!)
        (95.17, f"{v_sfx}\\relic_magical.wav",                     -9.5,  0.00, 180, 14000, 1.10, 0.003, 0.20),

        # 97.25s ACT VIII-C: +52 New Cards in Vanilla STS2 Card Frames (card_stack + card_slide!)
        (97.24, f"{v_sfx}\\card_stack.wav",                        -9.0, -0.15, 180, 14000, 0.65, 0.002, 0.12),
        (97.80, f"{v_sfx}\\card_slide.wav",                       -11.5,  0.20, 200, 14000, 0.45, 0.002, 0.08),
        (98.40, f"{v_sfx}\\card_slide.wav",                       -11.5, -0.20, 200, 14000, 0.45, 0.002, 0.08),

        # 99.33s ACT VIII-D: 81 Events Rapid Pure-Artwork Flash Reel!
        (99.32, f"{v_sfx}\\timeline_open_epoch.wav",              -10.2,  0.00, 160, 14000, 0.90, 0.002, 0.15),
        (100.18,f"{v_sfx}\\timeline_slide.wav",                   -13.5, -0.18, 220, 13000, 0.30, 0.002, 0.06),
        (101.02,f"{v_sfx}\\timeline_slide.wav",                   -13.5,  0.18, 220, 13000, 0.30, 0.002, 0.06),
        (101.88,f"{v_sfx}\\timeline_slide.wav",                   -13.0,  0.00, 220, 13000, 0.30, 0.002, 0.06),

        # 102.76s ACT VIII-E: Systems & Performance KPI Matrix
        (102.75,f"{v_sfx}\\timeline_unlock.wav",                  -10.5,  0.00, 160, 14000, 1.10, 0.002, 0.20),

        # 106.26s ACT IX: Climax Dual Death Finales
        (106.25,"sfx/minigames/cauldron_gong-01.wav",              -8.5,  0.00,  60, 12000, None, 0.002, 0.25),
        (106.30,"sfx/origin_fogmog/origin_fogmog_die-01.wav",     -15.5,  0.00,  45,  3200, 2.20, 0.04, 0.45),
        (110.92,"sfx/cave_god/toss_impact.mp3",                    -9.2,  0.00,  32,  5000, 1.80, 0.002, 0.35),

        # 113.90s End Card Drop-Out + 116.21s Final Stinger shimmer
        (113.89,"sfx/minigames/cauldron_gong-01.wav",              -7.2,  0.00,  55, 13500, None, 0.002, 0.35),
        (116.20,f"{v_sfx}\\enchant_shimmer.wav",                  -10.2,  0.00, 220, 15000, 1.80, 0.005, 0.35),
    ]

    for t0, rel, gdb, pan, hpf, lpf, md, fi, fo in cues:
        mix_into(
            sfx_bus, sfx(rel),
            start_sec=t0, gain_db=gdb, pan=pan,
            hpf_hz=hpf, lpf_hz=lpf, max_dur_sec=md,
            fade_in_sec=fi, fade_out_sec=fo,
        )

    # Sum buses with ~6 dB headroom prior to loudnorm
    raw_mix = (music_bus + sfx_bus) * db_to_lin(-1.5)

    # Guarantee smooth final tail fade to exact zero at 120.000s
    tail_s = int(round(1.40 * SR))
    raw_mix[-tail_s:] *= cosine_fade_out(tail_s, 1.5)[:, None]
    raw_mix[-64:] = 0.0

    assert not np.isnan(raw_mix).any(), "NaN in raw audio mix!"
    assert not np.isinf(raw_mix).any(), "Inf in raw audio mix!"
    peak_raw = float(np.max(np.abs(raw_mix)))
    rms_raw = float(np.sqrt(np.mean(raw_mix ** 2)))
    mono = raw_mix.mean(axis=1)
    rms_mono = float(np.sqrt(np.mean(mono ** 2)))
    mono_corr = float(np.corrcoef(raw_mix[:, 0], raw_mix[:, 1])[0, 1])
    print(f"Raw bus: peak={20*math.log10(peak_raw+1e-12):.2f} dBFS  "
          f"rms={20*math.log10(rms_raw+1e-12):.2f} dBFS  "
          f"mono_diff={20*math.log10((rms_mono+1e-12)/(rms_raw+1e-12)):+.2f} dB  "
          f"L/R corr={mono_corr:+.3f}")
    if peak_raw >= 0.98:
        scale = 0.89 / peak_raw
        raw_mix *= scale
        print(f"Scaled down by {20*math.log10(scale):.2f} dB for pre-master headroom.")

    raw_wav = out_dir / "v3_trailer_audio_raw_f32.wav"
    master_wav = out_dir / "v3_trailer_audio_master.wav"
    preview_mp3 = out_dir / "v3_trailer_audio_preview.mp3"

    write_wav_f32(raw_wav, raw_mix)
    ln = run_two_pass_loudnorm(raw_wav, master_wav, target_i=-15.0, target_tp=-1.0, target_lra=11.0)
    print("Two-pass loudnorm pass2:", json.dumps(ln["pass2"], indent=2))
    print("\nEBUR128 decoded master summary:\n" + measure_ebur128(master_wav))

    # Create lightweight 128k MP3 for fast audition via read_file
    subprocess.run([
        "ffmpeg", "-y", "-v", "error", "-i", str(master_wav),
        "-c:a", "libmp3lame", "-b:a", "128k", str(preview_mp3),
    ], check=True)

    # Save exact transition snippet clips (8-16s, 62-68s, 111-120s) for close audition
    for tag, ss, dur in [
        ("t1_coldopen_to_title", 7.0, 7.5),
        ("t2_ascii_to_realism", 59.5, 8.5),
        ("t3_finale_to_end", 110.0, 10.0),
    ]:
        subprocess.run([
            "ffmpeg", "-y", "-v", "error", "-ss", str(ss), "-t", str(dur),
            "-i", str(master_wav), "-c:a", "libmp3lame", "-b:a", "128k",
            str(out_dir / f"audition_{tag}.mp3"),
        ], check=True)

    print(f"Done! Master WAV: {master_wav} ({master_wav.stat().st_size/1048576:.2f} MiB)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
