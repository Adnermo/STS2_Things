#!/usr/bin/env python3
"""
STS2_Things (尖塔：琐事) v3.0.0 Trailer — Part 1 (Live-Rendered) Audio Mixer & Two-Pass Loudnorm Master.

Exact duration: 62.000s (48 kHz stereo, linear two-pass loudnorm to -15.0 LUFS-I, <= -1.0 dBTP).
Music bed: 100% UNCUT abyssal_inkmaw_boss_master.wav (102.0 BPM, 1 beat = 0.588235s, 1 bar = 2.352941s),
aligned so Bar 6 orchestral boom (src = 14.117647s) slams on T0 = 0.350s — leaving src 75.8..123.2s
ready to continue seamlessly when Part 2 (Bosses) is appended!

All SFX are genuine extracted vanilla STS2 audio (promo_v2/assets/audio/sfx/) or shipped repo sfx/**.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import re
import subprocess
from pathlib import Path

import numpy as np
from scipy.signal import butter, sosfiltfilt

SR = 48000
CHANNELS = 2
DURATION_SEC = 62.0
TOTAL_SAMPLES = int(round(DURATION_SEC * SR))  # 2,976,000 exact samples

# Shared exact beat-locked timeline constants (MUST stay identical to build_v3_0_0_trailer_part1.py!)
BPM = 102.0
BEAT = 60.0 / BPM           # 0.5882352941s
BAR = 4.0 * BEAT            # 2.3529411765s
T0 = 0.350                  # Bar 6 orchestral boom (src = 14.117647s) lands right here!
INKMAW_BOOM_SRC = 24.0 * BEAT  # 14.117647s

T_TITLE_END      = T0 + 8.0 * BEAT     #  5.0559s
T_MAP_END        = T0 + 20.0 * BEAT    # 12.1147s
T_PORTAL_MON_END = T0 + 22.5 * BEAT    # 13.5853s
T_NORMALS_END    = T0 + 38.5 * BEAT    # 22.9971s  (16 normals × 1 BEAT)
T_PORTAL_ELI_END = T0 + 41.0 * BEAT    # 24.4676s
T_ELITES_END     = T0 + 53.0 * BEAT    # 31.5265s  (6 elites × 2 BEATS)
T_PORTAL_RST_END = T0 + 55.5 * BEAT    # 32.9971s
T_REST_END       = T0 + 67.5 * BEAT    # 40.0559s  (dual split-screen 3 bars)
T_PORTAL_EVT_END = T0 + 70.0 * BEAT    # 41.5265s
T_EVENTS_END     = T0 + 84.0 * BEAT    # 49.7618s  (43 L/R shuffle + parcel wrap + stamp slam)
T_POTIONS_END    = T0 + 98.0 * BEAT    # 57.9971s  (drop + bounce + wave + grid + hover_tip)

# Sub-timings inside Events segment (local seconds from T_PORTAL_EVT_END)
EVT_SHUFFLE_SPAN = 4.25
EVT_WRAP_START   = 4.55
EVT_WRAP_END     = 6.00
EVT_STAMP_HIT    = 6.08  # exact slam frame onto wrapped paper parcel!


def event_card_land_times(n: int = 43, start_offset: float = 0.14, span: float = EVT_SHUFFLE_SPAN) -> list[float]:
    """Accelerating L/R alternating landing timestamps (local seconds in Events scene)."""
    if n <= 1:
        return [start_offset]
    weights = [((1.0 - i / float(n - 1)) ** 1.85) * 3.8 + 1.0 for i in range(n - 1)]
    total_w = sum(weights)
    ts = [start_offset]
    acc = start_offset
    for w in weights:
        acc += span * (w / total_w)
        ts.append(acc)
    return ts


def db_to_lin(db: float) -> float:
    return 10.0 ** (db / 20.0)


def decode_audio_f64(path: Path, sr: int = SR) -> np.ndarray:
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
    if abs(pan) < 1e-4:
        return arr
    angle = (pan + 1.0) * math.pi * 0.25
    out = arr.copy()
    out[:, 0] *= math.cos(angle) * math.sqrt(2.0)
    out[:, 1] *= math.sin(angle) * math.sqrt(2.0)
    return out


def mix_into(bus: np.ndarray, clip: np.ndarray, start_sec: float, gain_db: float,
             fade_in_sec: float = 0.003, fade_out_sec: float = 0.03,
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
        env = low + (1.0 - low) * cosine_fade_in(s3 - s2, 0.85)
        bus[s2:s3] *= env[:, None]


def apply_warm_lowpass_blend(bus: np.ndarray, t_start: float, t_hold_start: float,
                             t_hold_end: float, t_end: float, cutoff_hz: float = 2400.0,
                             wet_max: float = 0.68) -> None:
    """Blend a gentle warm lowpass filter over the music bed during the serene dual Rest Site scene."""
    s0 = max(0, int(round(t_start * SR)))
    s1 = max(s0, int(round(t_hold_start * SR)))
    s2 = max(s1, int(round(t_hold_end * SR)))
    s3 = min(len(bus), max(s2, int(round(t_end * SR))))
    if s3 - s0 < 128:
        return
    pad = min(s0, SR // 2)
    end_pad = min(len(bus) - s3, SR // 2)
    seg = bus[s0 - pad : s3 + end_pad]
    lp = lowpass(seg, cutoff_hz, order=2)[pad : pad + (s3 - s0)]
    env = np.zeros(s3 - s0, dtype=np.float64)
    if s1 > s0:
        env[: s1 - s0] = wet_max * cosine_fade_in(s1 - s0, 1.1)
    if s2 > s1:
        env[s1 - s0 : s2 - s0] = wet_max
    if s3 > s2:
        env[s2 - s0 :] = wet_max * cosine_fade_out(s3 - s2, 1.0)
    bus[s0:s3] = bus[s0:s3] * (1.0 - env[:, None]) + lp * env[:, None]


def write_wav_f32(path: Path, arr: np.ndarray) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    cmd = [
        "ffmpeg", "-y", "-v", "error",
        "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "pipe:0",
        "-c:a", "pcm_f32le", str(path),
    ]
    subprocess.run(cmd, input=arr.astype(np.float32).tobytes(), check=True)


def run_two_pass_loudnorm(raw_wav: Path, master_wav: Path, target_i: float = -15.0,
                          target_tp: float = -1.0, target_lra: float = 11.0) -> dict:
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
    return {"pass1": stats, "pass2": json.loads(m2.group(0)) if m2 else {}}


def measure_ebur128(wav_path: Path) -> str:
    cmd = ["ffmpeg", "-v", "info", "-i", str(wav_path), "-af", "ebur128=peak=true", "-f", "null", "-"]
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
    v_sfx = Path(r"d:\Things\Things-Workspace\promo_v2\assets\audio\sfx")

    music_bus = np.zeros((TOTAL_SAMPLES, CHANNELS), dtype=np.float64)
    sfx_bus = np.zeros((TOTAL_SAMPLES, CHANNELS), dtype=np.float64)

    # 1. Main uncut symphonic bed: abyssal_inkmaw_boss_master.wav (102.0 BPM exact)
    # Bar 6 orchestral boom (14.1176s) aligns to T0 = 0.350s!
    inkmaw = decode_audio_f64(repo / "source_assets/music/abyssal_inkmaw/abyssal_inkmaw_boss_master.wav")
    src_start = INKMAW_BOOM_SRC - T0  # 13.7676s
    ink_slice = inkmaw[int(round(src_start * SR)) :]
    mix_into(
        music_bus, ink_slice,
        start_sec=0.0, gain_db=-4.2,
        fade_in_sec=0.30, fade_out_sec=2.60,
        max_dur_sec=DURATION_SEC, hpf_hz=26.0,
        fade_in_pow=1.7, fade_out_pow=1.5,
    )

    # Serene atmospheric breath during the Dual Live Rest Site Split-Screen (32.5 -> 40.3s)
    # Blend gentle warm oboe ambience from depths_a1_explore lightly beneath filtered orchestra!
    apply_envelope_dip(music_bus, T_PORTAL_RST_END - 0.65, T_PORTAL_RST_END + 0.25,
                       T_REST_END - 0.55, T_REST_END + 0.55, dip_db=-7.2)
    apply_warm_lowpass_blend(music_bus, T_PORTAL_RST_END - 0.50, T_PORTAL_RST_END + 0.20,
                             T_REST_END - 0.45, T_REST_END + 0.45, cutoff_hz=1850.0, wet_max=0.72)
    depths_exp = decode_audio_f64(repo / "music/depths/depths_a1_explore.wav")
    mix_into(
        music_bus, depths_exp[int(round(6.0 * SR)) :],
        start_sec=T_PORTAL_RST_END - 0.35, gain_db=-4.5,
        fade_in_sec=0.85, fade_out_sec=1.05,
        max_dur_sec=(T_REST_END - T_PORTAL_RST_END) + 0.90,
        hpf_hz=80.0, lpf_hz=9500.0,
    )

    # Crisp micro tension breath right before the 「43 个新事件」 stamp slam!
    t_stamp = T_PORTAL_EVT_END + EVT_STAMP_HIT
    apply_envelope_dip(music_bus, t_stamp - 0.36, t_stamp - 0.18, t_stamp - 0.03, t_stamp + 0.06, dip_db=-5.0)

    # Gentle music fade into Part 1 ending card (58.0 -> 62.0s)
    apply_envelope_dip(music_bus, T_POTIONS_END - 0.10, T_POTIONS_END + 0.60,
                       DURATION_SEC, DURATION_SEC, dip_db=-9.0)

    # 2. Cached SFX helper
    cache: dict[str, np.ndarray] = {}

    def sfx(path_or_rel: str | Path) -> np.ndarray:
        p = Path(path_or_rel)
        if not p.is_absolute():
            p = repo / p
        k = str(p)
        if k not in cache:
            cache[k] = decode_audio_f64(p)
        return cache[k]

    def cue(t0: float, path: str | Path, gdb: float, pan: float = 0.0,
            hpf: float | None = None, lpf: float | None = None,
            md: float | None = None, fi: float = 0.002, fo: float = 0.08) -> None:
        mix_into(sfx_bus, sfx(path), t0, gdb, fade_in_sec=fi, fade_out_sec=fo,
                 pan=pan, max_dur_sec=md, hpf_hz=hpf, lpf_hz=lpf)

    # --- Scene 1: Opening Title Slam (T0 = 0.350s) ---
    cue(T0 - 0.01, "sfx/minigames/cauldron_gong-01.wav", -7.8, 0.0, 60, 12500, None, 0.002, 0.30)
    cue(T0 - 0.02, "sfx/cave_god/toss_impact.mp3", -10.5, 0.0, 32, 4600, 1.80, 0.002, 0.35)
    cue(T0 + 0.02, v_sfx / "logo_echo.wav", -11.8, 0.0, 90, 13000, 2.80, 0.004, 0.40)

    # --- Scene 2: Top-to-Bottom Live Map Scroll (5.056 -> 12.115s) ---
    cue(T_TITLE_END - 0.02, v_sfx / "map_open.wav", -7.2, 0.0, 120, 13500, 1.25, 0.002, 0.14)
    cue(T_TITLE_END + 0.12, "sfx/events/event_stone_door-01.wav", -13.5, -0.08, 60, 6500, 1.60, 0.01, 0.25)
    cue(T_TITLE_END + 1.60, v_sfx / "map_draw.wav", -12.8, -0.15, 220, 11000, 0.85, 0.01, 0.18)

    # --- Scene 3: Map Portal #1 -> map_monster ---
    cue(T_MAP_END + 0.18, v_sfx / "map_select.wav", -6.2, -0.12, 140, 14000, 0.85, 0.002, 0.12)
    cue(T_PORTAL_MON_END - 0.30, v_sfx / "wipe_map.wav", -7.8, 0.0, 120, 13000, 0.60, 0.005, 0.12)
    cue(T_PORTAL_MON_END - 0.02, v_sfx / "battle_start.wav", -11.5, 0.0, 100, 12000, 1.10, 0.003, 0.20)

    # --- Scene 4: 16 Normal/Weak Monster Attack-Peak Flashbacks (1 BEAT each, exact hit at +0.5 BEAT!) ---
    normal_hits = [
        (v_sfx / "regent_slash.wav",    -11.2, 220, 13000),  # stained_glass_sparrows
        (v_sfx / "hit_med_1.wav",       -10.8, 120, 11500),  # unframed_portrait
        (v_sfx / "ironclad_slash.wav",  -11.4, 160, 12500),  # arsonist
        (v_sfx / "epoch_click.wav",      -9.8, 260, 14000),  # timewarp_pocketwatch
        (v_sfx / "hit_heavy_1.wav",     -10.6,  80, 11000),  # sun_moon_totems
        (v_sfx / "wipe_silent.wav",     -11.8, 180, 13000),  # lantern_snuffer
        (v_sfx / "regent_slash.wav",    -11.0, 200, 13000),  # twin_astrolabe
        (v_sfx / "impact_stone_1.wav",  -10.0,  75, 11500),  # corridor_mason
        (v_sfx / "impact_armor_big.wav",-11.2,  90, 12000),  # tetra_construct
        (v_sfx / "card_impact_single.wav",-9.8,180, 13500),  # misprint_type_imps
        (v_sfx / "ironclad_slash.wav",  -11.2, 160, 12500),  # ticket_inspector
        (v_sfx / "hit_med_1.wav",       -10.8, 120, 12000),  # dining_car_waiter
        (v_sfx / "wipe_ironclad.wav",   -11.6, 180, 13000),  # teapot_seagull
        (v_sfx / "regent_slash.wav",    -11.0, 220, 13500),  # bloodwing_moth
        (v_sfx / "impact_slime.wav",    -10.8, 110, 11000),  # hanging_worms
        (v_sfx / "hit_heavy_2.wav",      -9.8,  70, 12000),  # hanging_cocoon
    ]
    for i, (spath, gdb, hpf, lpf) in enumerate(normal_hits):
        t_hit = T_PORTAL_MON_END + (i + 0.5) * BEAT
        pan = -0.14 if i % 2 == 0 else 0.14
        cue(t_hit - 0.01, spath, gdb, pan, hpf, lpf, 0.42, 0.001, 0.07)

    # --- Scene 5: Map Portal #2 -> map_elite ---
    cue(T_NORMALS_END + 0.18, v_sfx / "map_select.wav", -5.8, 0.14, 130, 14000, 0.85, 0.002, 0.12)
    cue(T_PORTAL_ELI_END - 0.30, v_sfx / "wipe_map.wav", -7.5, 0.0, 110, 13000, 0.60, 0.005, 0.12)
    cue(T_PORTAL_ELI_END - 0.02, "sfx/minigames/cauldron_gong-01.wav", -10.2, 0.0, 65, 11500, 1.80, 0.002, 0.30)

    # --- Scene 6: 6 Elite Monster Attack-Peak Flashbacks (2 BEATS each, exact hit at +0.92 BEAT!) ---
    elite_hits = [
        (v_sfx / "cavegod_slam.wav",               -7.8,  45, 10500),  # eclipse_devourer
        (v_sfx / "impact_stone_big.wav",           -8.2,  55, 11500),  # greedy_tome
        (v_sfx / "ironclad_whirlwind.wav",         -9.0, 120, 13000),  # vakuu_remnant
        ("sfx/minigames/bilge_mine-01.wav",        -8.6,  42,  9500),  # brake_fiend
        ("sfx/monsters/train_car_wreck-01.wav",    -8.4,  45, 10000),  # coalbelly_furnace
        (v_sfx / "wg_stomp.wav",                   -7.5,  38, 10500),  # corsair_galleon
    ]
    for i, (spath, gdb, hpf, lpf) in enumerate(elite_hits):
        t_hit = T_PORTAL_ELI_END + (i * 2.0 + 1.0) * BEAT
        cue(t_hit - 0.015, spath, gdb, 0.0, hpf, lpf, 0.85, 0.001, 0.14)
        cue(t_hit - 0.005, v_sfx / ("hit_heavy_1.wav" if i % 2 == 0 else "hit_heavy_2.wav"),
            -11.2, 0.0, 70, 12000, 0.48, 0.001, 0.08)

    # --- Scene 7: Map Portal #3 -> map_rest (Split-Screen Sanctuary!) ---
    cue(T_ELITES_END + 0.18, v_sfx / "map_select.wav", -7.2, 0.0, 140, 13000, 0.85, 0.002, 0.14)
    cue(T_PORTAL_RST_END - 0.05, v_sfx / "bell_bowl.wav", -8.8, 0.0, 180, 12000, 2.80, 0.008, 0.65)
    cue(T_PORTAL_RST_END + 0.02, v_sfx / "enchant_shimmer.wav", -12.8, 0.0, 320, 14000, 1.80, 0.02, 0.45)

    # --- Scene 9: Map Portal #4 -> map_unknown (43 Events!) ---
    cue(T_REST_END + 0.18, v_sfx / "map_select.wav", -6.2, 0.0, 140, 14000, 0.85, 0.002, 0.12)
    cue(T_PORTAL_EVT_END - 0.18, v_sfx / "deck_open.wav", -7.5, 0.0, 180, 14000, 0.80, 0.003, 0.12)

    # --- Scene 10: 43 Events Alternating L/R Accelerating Shuffle + Paper Parcel Wrap + Stamp Slam! ---
    land_ts = event_card_land_times(43)
    for i, lt in enumerate(land_ts):
        frac = i / 42.0
        pan = -0.52 if (i % 2 == 0) else 0.52
        # Soften density slightly as riffle speeds up to keep crystal crisp transient separation!
        gdb = -10.8 - 4.4 * (frac ** 1.15)
        if i % 3 == 0:
            sp = v_sfx / "card_impact_single.wav"
        elif i % 3 == 1:
            sp = v_sfx / "card_slide.wav"
        else:
            sp = v_sfx / "epoch_click.wav"
        # Thin slightly at extreme speed (still >32 crisp hits audible!)
        if i < 24 or i % 2 == 0 or i == 42:
            cue(T_PORTAL_EVT_END + lt - 0.02, sp, gdb, pan, 260, 14500, 0.16, 0.001, 0.035)

    # Paper parcel 4 flaps folding neatly over the stacked event pile
    for fi, foff in enumerate((0.02, 0.28, 0.54, 0.80)):
        cue(T_PORTAL_EVT_END + EVT_WRAP_START + foff, v_sfx / "map_open.wav" if fi in (0, 2) else v_sfx / "card_stack.wav",
            -9.4, -0.22 if fi == 2 else (0.22 if fi == 3 else 0.0), 180, 13000, 0.34, 0.004, 0.09)
    # Twine tie cinch
    cue(T_PORTAL_EVT_END + EVT_WRAP_START + 1.10, v_sfx / "chain_windup.wav", -13.0, 0.0, 500, 13500, 0.28, 0.005, 0.08)

    # STAMP SLAM: 「43 个新事件」!!
    cue(t_stamp - 0.008, v_sfx / "impact_stone_big.wav", -6.2, 0.0, 48, 11000, 0.90, 0.001, 0.20)
    cue(t_stamp - 0.004, v_sfx / "relic_heavy.wav", -6.8, 0.0, 90, 13000, 0.70, 0.001, 0.14)
    cue(t_stamp + 0.010, v_sfx / "bell_tingsha.wav", -12.0, 0.0, 600, 15000, 0.90, 0.002, 0.25)

    # --- Scene 11: Dedicated Potion Drop-Bounce-Wave-Grid Showcase ---
    tp = T_EVENTS_END
    # Hero single bottle landing at tl=0.34s + bounce at tl=0.67s
    cue(tp + 0.34, v_sfx / "relic_heavy.wav", -5.2, 0.0, 70, 12000, 0.65, 0.001, 0.12)
    cue(tp + 0.35, v_sfx / "bell_tingsha.wav", -7.0, 0.0, 450, 15000, 0.85, 0.001, 0.18)
    cue(tp + 0.67, v_sfx / "gold_1.wav", -8.8, 0.0, 400, 15000, 0.35, 0.001, 0.08)
    # Radial wave cascade of 28 unique mod potions (tl = 1.25 .. 2.55s)
    for woff, wfile, wdb, wpan in [
        (1.26, "epoch_click.wav", -8.6, -0.25),
        (1.42, "gold_1.wav",      -9.0,  0.25),
        (1.58, "epoch_click.wav", -8.4, -0.45),
        (1.74, "gold_1.wav",      -8.8,  0.45),
        (1.90, "gold_many.wav",   -7.0,  0.00),
        (2.26, "relic_activate.wav", -8.0, 0.00),
    ]:
        cue(tp + woff, v_sfx / wfile, wdb, wpan, 240, 14500, 0.85, 0.002, 0.14)
    # Tooltip spotlight switches (tl = 3.75s -> Tetra-Core Plasma, tl = 5.95s -> Prism Phial)
    cue(tp + 3.75, v_sfx / "ui_hover.wav", -7.2,  0.15, 250, 14000, 0.30, 0.001, 0.06)
    cue(tp + 5.95, v_sfx / "ui_hover.wav", -7.2, -0.15, 250, 14000, 0.30, 0.001, 0.06)

    # --- Scene 12: Clean Part 1 Ending Shimmer (57.997 -> 62.000s) ---
    cue(T_POTIONS_END + 0.02, "sfx/minigames/cauldron_gong-01.wav", -8.6, 0.0, 58, 12500, 3.60, 0.002, 0.70)
    cue(T_POTIONS_END + 0.25, v_sfx / "enchant_shimmer.wav", -10.8, 0.0, 260, 15000, 2.20, 0.01, 0.55)

    # Sum buses with clean headroom
    raw_mix = (music_bus + sfx_bus) * db_to_lin(-1.5)
    tail_s = int(round(1.45 * SR))
    raw_mix[-tail_s:] *= cosine_fade_out(tail_s, 1.5)[:, None]
    raw_mix[-64:] = 0.0

    assert not np.isnan(raw_mix).any(), "NaN in raw audio mix!"
    assert not np.isinf(raw_mix).any(), "Inf in raw audio mix!"
    peak_raw = float(np.max(np.abs(raw_mix)))
    rms_raw = float(np.sqrt(np.mean(raw_mix ** 2)))
    mono_corr = float(np.corrcoef(raw_mix[:, 0], raw_mix[:, 1])[0, 1])
    print(f"Raw bus: peak={20*math.log10(peak_raw+1e-12):.2f} dBFS  "
          f"rms={20*math.log10(rms_raw+1e-12):.2f} dBFS  L/R corr={mono_corr:+.3f}")
    if peak_raw >= 0.96:
        scale = 0.88 / peak_raw
        raw_mix *= scale
        print(f"Scaled down by {20*math.log10(scale):.2f} dB for headroom.")

    raw_wav = out_dir / "v3_trailer_part1_audio_raw_f32.wav"
    master_wav = out_dir / "v3_trailer_part1_audio_master.wav"
    write_wav_f32(raw_wav, raw_mix)
    ln = run_two_pass_loudnorm(raw_wav, master_wav, target_i=-15.5, target_tp=-1.0, target_lra=11.0)
    print("Two-pass loudnorm pass2:", json.dumps(ln["pass2"], indent=2))
    print("\nEBUR128 decoded master summary:\n" + measure_ebur128(master_wav))

    # Temporary short MP3 audition snippets (cleaned up before final delivery!)
    for tag, ss, dur in [
        ("p1_open_map", 0.0, 7.0),
        ("p1_monsters_elites", 13.0, 13.0),
        ("p1_rest_and_events_stamp", 39.5, 11.0),
        ("p1_potions_end", 49.5, 12.5),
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
