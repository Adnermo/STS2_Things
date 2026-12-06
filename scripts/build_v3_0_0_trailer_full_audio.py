#!/usr/bin/env python3
"""
STS2_Things (尖塔：琐事) v3.0.0 Release Trailer — COMPLETE FULL VERSION Audio Mixer (110.000s).

Seamlessly pairs 100% UNCUT abyssal_inkmaw_boss_master.wav (102.0 BPM, src 13.7676s -> 123.200s):
  - 0.000 -> 57.997s (0..98B):   Exact verified Part 1 cues (Title, Map, 16 Normals, 6 Elites,
                                  Dual Live Rest Sites w/ warm LPF + depths oboe, 43 Events L/R
                                  shuffle + 3D paper wrap + 「43 个新事件」 stamp, Potions showcase).
  - 57.997 -> 103.879s (98..176B): BOSS FINALE (Map Boss Ascent -> Boss I Imagination Beast 8-world
                                   ostinato flashbacks + 6-blade shutter silence snap + Realism ocean ->
                                   Map Portal #6 -> Boss II Moon / Sun / Eclipse Convergence / Solunar
                                   Diamond Ring -> Accelerating 1B -> 0.5B -> Triple-Impact Barrage!).
  - 103.879 -> 110.000s (176B..):  Cliff drop-out Gong + Final Stinger @ 106.232s + smooth silence tail.

Two-pass PURE LINEAR loudnorm target (-15.5 LUFS-I, TP <= -1.0 dBTP, LRA 11.0).
"""

from __future__ import annotations

import argparse
import json
import math
import subprocess
import sys
from pathlib import Path

import numpy as np

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from build_v3_0_0_trailer_part1_audio import (  # noqa: E402
    BAR,
    BEAT,
    BPM,
    CHANNELS,
    EVT_STAMP_HIT,
    EVT_WRAP_START,
    INKMAW_BOOM_SRC,
    SR,
    T0,
    T_ELITES_END,
    T_EVENTS_END,
    T_MAP_END,
    T_NORMALS_END,
    T_PORTAL_ELI_END,
    T_PORTAL_EVT_END,
    T_PORTAL_MON_END,
    T_PORTAL_RST_END,
    T_POTIONS_END,
    T_REST_END,
    T_TITLE_END,
    apply_envelope_dip,
    apply_warm_lowpass_blend,
    cosine_fade_out,
    db_to_lin,
    decode_audio_f64,
    event_card_land_times,
    measure_ebur128,
    mix_into,
    write_wav_f32,
)

FULL_DURATION_SEC = 116.0
FULL_TOTAL_SAMPLES = int(round(FULL_DURATION_SEC * SR))  # 5,568,000 exact samples

# =========================================================================
# Exact Beat-Locked Boss Finale + Compact 6s Settings Epilogue Timeline (116.000s)
# =========================================================================
T_PORTAL_IB_END   = T0 + 104.0 * BEAT  #  61.5265s  (Bar 26.0, 0% pristine corridor -> Starry Night corruption!)
# 3-pulse Starry Night opening corruption spans f=12..204 (0.20..3.40s into clip)
IB_CORRUPT_PEAKS  = (42, 108, 174)     # 3 painterly oil brush surges (0->33->66->100%)
IB_CORRUPT_DONE_F = 204                #  3.400s into clip = 64.9265s (100% Starry Night!)
# Exact accelerating GPU radial-wave start frames inside ib_8worlds_sweep_1080p60.mp4 (60fps):
#   f=240 inkwash (1.22s) -> f=313 collage (1.05s) -> f=376 picasso (0.92s)
#   -> f=431 aero (0.80s) -> f=479 maximalist (0.73s) -> f=523 ascii (0.70s)
IB_WAVE_FRAMES    = (240, 313, 376, 431, 479, 523)
IB_REALISM_FRAME  = 594                #  9.900s into clip = 71.4265s (GPU 6-blade SLR aperture wave!)
T_IB_STARRY_END   = T_PORTAL_IB_END + IB_WAVE_FRAMES[0] / 60.0  # 65.5265s
T_IB_6WORLDS_END  = T0 + 120.0 * BEAT  #  70.9382s  (accelerando sweep done -> shutter silence breath!)
T_IB_SHUTTER_END  = T_PORTAL_IB_END + IB_REALISM_FRAME / 60.0   # 71.4265s (GPU 6-blade aperture opens!)
T_IB_REALISM_END  = T0 + 128.0 * BEAT  #  75.6441s  (35mm stormy lighthouse ocean live 60fps!)
T_PORTAL_SM_END   = T0 + 132.0 * BEAT  #  77.9971s  (4B whip-pan across map top to Sun & Moon emblem)
T_SM_MOON_END     = T0 + 142.0 * BEAT  #  83.8794s  (10B = 5.882s Phase I silky C2 Moon Rise!)
T_SM_SUN_END      = T0 + 154.0 * BEAT  #  90.9382s  (12B = 7.059s Phase II Dawn -> colossal C2 Sun Rise!)
T_SM_DR_PEAK      = T0 + 168.0 * BEAT  #  99.1735s  (Exact tl=8.235s Diamond Ring on -9.7 dB PEAK!)
T_SM_FUSION_END   = T0 + 173.0 * BEAT  # 102.1147s  (19B = 11.176s Phase III C2 Eclipse Fusion!)
T_SPLIT_END       = T0 + 176.0 * BEAT  # 103.8794s  (3B = 1.765s 60fps Diagonal Dual-Boss Split -> CLIFF!)
T_SETTINGS_END    = T0 + 186.0 * BEAT  # 109.7618s  (10B = 5.882s Compact 3-Act Live Settings Page Showcase!)
T_END_STINGER     = T0 + 190.0 * BEAT  # 112.1147s  (+4B final orchestral sub-bass stinger + chime!)
SM_OVERLAP_LEAD_F = 26                 # 0.4333s live moving cross-dissolve lead-in on sm_02 & sm_03!


def run_two_pass_loudnorm_full(raw_wav: Path, master_wav: Path, target_i: float = -15.6,
                               target_tp: float = -1.0, target_lra: float = 12.0) -> dict:
    import re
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
        f"apad=whole_dur={FULL_DURATION_SEC},atrim=0:{FULL_DURATION_SEC}"
    )
    cmd2 = [
        "ffmpeg", "-y", "-v", "info", "-i", str(raw_wav),
        "-af", af, "-ar", str(SR), "-ac", "2", "-c:a", "pcm_s24le", str(master_wav),
    ]
    r2 = subprocess.run(cmd2, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, check=True)
    m2 = re.search(r"\{[^{}]*\"output_i\"[^{}]*\}", r2.stderr, re.S)
    return {"pass1": stats, "pass2": json.loads(m2.group(0)) if m2 else {}}


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--repo", default=r"d:\Things\Things-Workspace\STS2_Things")
    ap.add_argument("--out-dir", default=r"d:\Things\Things-Workspace\STS2_Things\build\trailer")
    args = ap.parse_args()

    repo = Path(args.repo)
    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    v_sfx = Path(r"d:\Things\Things-Workspace\promo_v2\assets\audio\sfx")

    music_bus = np.zeros((FULL_TOTAL_SAMPLES, CHANNELS), dtype=np.float64)
    sfx_bus = np.zeros((FULL_TOTAL_SAMPLES, CHANNELS), dtype=np.float64)

    # 1. Symphonic arc: abyssal_inkmaw_boss_master.wav (100% UNCUT from 0.000 -> 103.879s cliff drop-out!)
    # Bar 6 boom (src 14.1176s) -> T0=0.350s; Cliff drop-out (src 117.6471s) -> 103.8794s!
    inkmaw = decode_audio_f64(repo / "source_assets/music/abyssal_inkmaw/abyssal_inkmaw_boss_master.wav")
    src_start = INKMAW_BOOM_SRC - T0  # 13.7676s
    cliff_src = src_start + T_SPLIT_END  # 117.6471s
    ink_main = inkmaw[int(round(src_start * SR)) : int(round((cliff_src + 1.85) * SR))]
    mix_into(
        music_bus, ink_main,
        start_sec=0.0, gain_db=-4.2,
        fade_in_sec=0.30, fade_out_sec=1.65,
        max_dur_sec=T_SPLIT_END + 1.85, hpf_hz=26.0,
        fade_in_pow=1.7, fade_out_pow=1.6,
    )
    # 1b. Authentic Bar 45 sub-bass stinger & natural orchestral tail placed seamlessly on Grand End Card (109.762 -> 116.0s)!
    ink_tail = inkmaw[int(round((cliff_src + 0.08) * SR)) :]
    mix_into(
        music_bus, ink_tail,
        start_sec=T_SETTINGS_END + 0.08, gain_db=-4.0,
        fade_in_sec=0.45, fade_out_sec=1.65,
        max_dur_sec=FULL_DURATION_SEC - (T_SETTINGS_END + 0.08), hpf_hz=26.0,
        fade_in_pow=1.4, fade_out_pow=1.5,
    )

    # Serene atmospheric breath during Dual Live Rest Sites (32.5 -> 40.3s)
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
    # Compact serene original ambient bed under Live Settings Page Showcase (103.88 -> 109.76s, copyright-safe!)
    mix_into(
        music_bus, depths_exp[int(round(22.0 * SR)) :],
        start_sec=T_SPLIT_END + 0.12, gain_db=-4.2,
        fade_in_sec=0.75, fade_out_sec=1.10,
        max_dur_sec=(T_SETTINGS_END - T_SPLIT_END) + 0.65,
        hpf_hz=65.0, lpf_hz=11500.0,
    )

    # Dramatic micro-breaths on music bus before iconic hero hits:
    # (a) 「43 个新事件」 stamp slam
    t_stamp = T_PORTAL_EVT_END + EVT_STAMP_HIT
    apply_envelope_dip(music_bus, t_stamp - 0.36, t_stamp - 0.18, t_stamp - 0.03, t_stamp + 0.06, dip_db=-5.0)
    # (b) Pre-Boss I Imagination Beast slam tension catch (61.22 -> 61.52s)
    apply_envelope_dip(music_bus, T_PORTAL_IB_END - 0.38, T_PORTAL_IB_END - 0.20, T_PORTAL_IB_END - 0.04, T_PORTAL_IB_END + 0.04, dip_db=-4.2)
    # (c) BEAST OF REALISM 6-BLADE SHUTTER SNAP — GOOSEBUMPS DROP-OUT!! (70.94 -> 71.43s)
    apply_envelope_dip(music_bus, T_IB_6WORLDS_END - 0.10, T_IB_6WORLDS_END + 0.06, T_IB_SHUTTER_END - 0.06, T_IB_SHUTTER_END + 0.04, dip_db=-10.5)
    # (d) Subtle hush right before Eclipse Warning twilight begins @ 90.938s (154B)
    apply_envelope_dip(music_bus, T_SM_SUN_END - 0.28, T_SM_SUN_END - 0.10, T_SM_SUN_END + 0.04, T_SM_SUN_END + 0.22, dip_db=-3.6)
    # (e) Dramatic breath duck right before -9.7 dB Diamond Ring Totality eruption @ 99.174s (168B)!
    apply_envelope_dip(music_bus, T_SM_DR_PEAK - 0.34, T_SM_DR_PEAK - 0.14, T_SM_DR_PEAK - 0.03, T_SM_DR_PEAK + 0.03, dip_db=-6.2)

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

    # =========================================================================
    # PART 1 CUES (0.000 -> 57.997s — identical to verified Part 1!)
    # =========================================================================
    cue(T0 - 0.01, "sfx/minigames/cauldron_gong-01.wav", -8.0, 0.0, 60, 12500, None, 0.002, 0.30)
    cue(T0 - 0.02, "sfx/cave_god/toss_impact.mp3", -10.8, 0.0, 32, 4600, 1.80, 0.002, 0.35)
    cue(T0 + 0.02, v_sfx / "logo_echo.wav", -12.0, 0.0, 90, 13000, 2.80, 0.004, 0.40)

    cue(T_TITLE_END - 0.02, v_sfx / "map_open.wav", -7.4, 0.0, 120, 13500, 1.25, 0.002, 0.14)
    cue(T_TITLE_END + 0.12, "sfx/events/event_stone_door-01.wav", -13.5, -0.08, 60, 6500, 1.60, 0.01, 0.25)
    cue(T_TITLE_END + 1.60, v_sfx / "map_draw.wav", -12.8, -0.15, 220, 11000, 0.85, 0.01, 0.18)

    cue(T_MAP_END + 0.18, v_sfx / "map_select.wav", -6.4, -0.12, 140, 14000, 0.85, 0.002, 0.12)
    cue(T_PORTAL_MON_END - 0.30, v_sfx / "wipe_map.wav", -7.8, 0.0, 120, 13000, 0.60, 0.005, 0.12)
    cue(T_PORTAL_MON_END - 0.02, v_sfx / "battle_start.wav", -11.5, 0.0, 100, 12000, 1.10, 0.003, 0.20)

    normal_hits = [
        (v_sfx / "regent_slash.wav",      -11.2, 220, 13000),
        (v_sfx / "hit_med_1.wav",         -10.8, 120, 11500),
        (v_sfx / "ironclad_slash.wav",    -11.4, 160, 12500),
        (v_sfx / "epoch_click.wav",        -9.8, 260, 14000),
        (v_sfx / "hit_heavy_1.wav",       -10.6,  80, 11000),
        (v_sfx / "wipe_silent.wav",       -11.8, 180, 13000),
        (v_sfx / "regent_slash.wav",      -11.0, 200, 13000),
        (v_sfx / "impact_stone_1.wav",    -10.0,  75, 11500),
        (v_sfx / "impact_armor_big.wav",  -11.2,  90, 12000),
        (v_sfx / "card_impact_single.wav", -9.8, 180, 13500),
        (v_sfx / "ironclad_slash.wav",    -11.2, 160, 12500),
        (v_sfx / "hit_med_1.wav",         -10.8, 120, 12000),
        (v_sfx / "wipe_ironclad.wav",     -11.6, 180, 13000),
        (v_sfx / "regent_slash.wav",      -11.0, 220, 13500),
        (v_sfx / "impact_slime.wav",      -10.8, 110, 11000),
        (v_sfx / "hit_heavy_2.wav",        -9.8,  70, 12000),
    ]
    for i, (spath, gdb, hpf, lpf) in enumerate(normal_hits):
        cue(T_PORTAL_MON_END + (i + 0.5) * BEAT - 0.01, spath, gdb, -0.14 if i % 2 == 0 else 0.14, hpf, lpf, 0.42, 0.001, 0.07)

    cue(T_NORMALS_END + 0.18, v_sfx / "map_select.wav", -6.0, 0.14, 130, 14000, 0.85, 0.002, 0.12)
    cue(T_PORTAL_ELI_END - 0.30, v_sfx / "wipe_map.wav", -7.5, 0.0, 110, 13000, 0.60, 0.005, 0.12)
    cue(T_PORTAL_ELI_END - 0.02, "sfx/minigames/cauldron_gong-01.wav", -10.4, 0.0, 65, 11500, 1.80, 0.002, 0.30)

    elite_hits = [
        (v_sfx / "cavegod_slam.wav",            -8.2,  45, 10500),
        (v_sfx / "impact_stone_big.wav",        -8.6,  55, 11500),
        (v_sfx / "ironclad_whirlwind.wav",      -9.2, 120, 13000),
        ("sfx/minigames/bilge_mine-01.wav",     -8.8,  42,  9500),
        ("sfx/monsters/train_car_wreck-01.wav", -8.6,  45, 10000),
        (v_sfx / "wg_stomp.wav",                -8.0,  38, 10500),
    ]
    for i, (spath, gdb, hpf, lpf) in enumerate(elite_hits):
        th = T_PORTAL_ELI_END + (i * 2.0 + 1.0) * BEAT
        cue(th - 0.015, spath, gdb, 0.0, hpf, lpf, 0.85, 0.001, 0.14)
        cue(th - 0.005, v_sfx / ("hit_heavy_1.wav" if i % 2 == 0 else "hit_heavy_2.wav"), -11.4, 0.0, 70, 12000, 0.48, 0.001, 0.08)

    cue(T_ELITES_END + 0.18, v_sfx / "map_select.wav", -7.2, 0.0, 140, 13000, 0.85, 0.002, 0.14)
    cue(T_PORTAL_RST_END - 0.05, v_sfx / "bell_bowl.wav", -8.8, 0.0, 180, 12000, 2.80, 0.008, 0.65)
    cue(T_PORTAL_RST_END + 0.02, v_sfx / "enchant_shimmer.wav", -12.8, 0.0, 320, 14000, 1.80, 0.02, 0.45)

    cue(T_REST_END + 0.18, v_sfx / "map_select.wav", -6.2, 0.0, 140, 14000, 0.85, 0.002, 0.12)
    cue(T_PORTAL_EVT_END - 0.18, v_sfx / "deck_open.wav", -7.5, 0.0, 180, 14000, 0.80, 0.003, 0.12)

    land_ts = event_card_land_times(43)
    for i, lt in enumerate(land_ts):
        frac = i / 42.0
        pan = -0.52 if (i % 2 == 0) else 0.52
        gdb = -10.8 - 4.4 * (frac ** 1.15)
        sp = v_sfx / ("card_impact_single.wav" if i % 3 == 0 else ("card_slide.wav" if i % 3 == 1 else "epoch_click.wav"))
        if i < 24 or i % 2 == 0 or i == 42:
            cue(T_PORTAL_EVT_END + lt - 0.02, sp, gdb, pan, 260, 14500, 0.16, 0.001, 0.035)
    for fi, foff in enumerate((0.02, 0.28, 0.54, 0.80)):
        cue(T_PORTAL_EVT_END + EVT_WRAP_START + foff, v_sfx / ("map_open.wav" if fi in (0, 2) else "card_stack.wav"),
            -9.4, -0.22 if fi == 2 else (0.22 if fi == 3 else 0.0), 180, 13000, 0.34, 0.004, 0.09)
    cue(T_PORTAL_EVT_END + EVT_WRAP_START + 1.08, v_sfx / "chain_windup.wav", -13.0, 0.0, 500, 13500, 0.28, 0.005, 0.08)
    cue(t_stamp - 0.008, v_sfx / "impact_stone_big.wav", -6.6, 0.0, 48, 11000, 0.90, 0.001, 0.20)
    cue(t_stamp - 0.004, v_sfx / "relic_heavy.wav", -7.2, 0.0, 90, 13000, 0.70, 0.001, 0.14)
    cue(t_stamp + 0.010, v_sfx / "bell_tingsha.wav", -12.0, 0.0, 600, 15000, 0.90, 0.002, 0.25)

    tp = T_EVENTS_END
    cue(tp + 0.34, v_sfx / "relic_heavy.wav", -5.8, 0.0, 70, 12000, 0.65, 0.001, 0.12)
    cue(tp + 0.35, v_sfx / "bell_tingsha.wav", -7.4, 0.0, 450, 15000, 0.85, 0.001, 0.18)
    cue(tp + 0.67, v_sfx / "gold_1.wav", -9.0, 0.0, 400, 15000, 0.35, 0.001, 0.08)
    for woff, wfile, wdb, wpan in [
        (1.26, "epoch_click.wav", -8.6, -0.25),
        (1.42, "gold_1.wav",      -9.0,  0.25),
        (1.58, "epoch_click.wav", -8.4, -0.45),
        (1.74, "gold_1.wav",      -8.8,  0.45),
        (1.90, "gold_many.wav",   -7.2,  0.00),
        (2.26, "relic_activate.wav", -8.2, 0.00),
    ]:
        cue(tp + woff, v_sfx / wfile, wdb, wpan, 240, 14500, 0.85, 0.002, 0.14)
    cue(tp + 3.75, v_sfx / "ui_hover.wav", -7.4,  0.15, 250, 14000, 0.30, 0.001, 0.06)
    cue(tp + 5.95, v_sfx / "ui_hover.wav", -7.4, -0.15, 250, 14000, 0.30, 0.001, 0.06)

    # =========================================================================
    # PART 2 — BOSS FINALE CUES (57.997 -> 110.000s, PURE RHYTHM & WEIGHT!)
    # =========================================================================
    # Portal #5: Ascent to Twin Boss Map Top -> Imagination Beast (57.997 -> 61.526s)
    cue(T_POTIONS_END + 0.02, v_sfx / "map_open.wav", -7.6, 0.0, 110, 13000, 1.15, 0.003, 0.16)
    cue(T_POTIONS_END + 0.40, "sfx/origin_fogmog/origin_fogmog_summon-01.wav", -12.5, 0.0, 45, 5800, 3.15, 1.45, 0.15)
    cue(T_POTIONS_END + 1.55, "sfx/the_legacy/HeartBeat_1.ogg", -10.5, 0.0, 28, 1800, 0.90, 0.01, 0.15)
    cue(T_POTIONS_END + 2.05, v_sfx / "map_select.wav", -5.6, 0.18, 120, 14000, 0.90, 0.002, 0.12)
    cue(T_PORTAL_IB_END - 0.30, v_sfx / "wipe_map.wav", -7.2, 0.0, 100, 13000, 0.55, 0.005, 0.10)

    # BOSS I — IMAGINATION BEAST (0%->100% STARRY NIGHT CORRUPTION + 6 ACCELERATING WAVE TRANSITIONS!)
    cue(T_PORTAL_IB_END - 0.01, "sfx/minigames/cauldron_gong-01.wav", -7.8, 0.0, 58, 12500, None, 0.002, 0.30)
    cue(T_PORTAL_IB_END - 0.02, "sfx/cave_god/toss_impact.mp3", -9.6, 0.0, 32, 4600, 1.60, 0.002, 0.30)
    # 3 painterly oil brush corruption surges (0% -> 33% -> 66% -> 100% Starry Night!)
    for ci, cf_pk in enumerate(IB_CORRUPT_PEAKS):
        tc = T_PORTAL_IB_END + cf_pk / 60.0
        cue(tc - 0.05, "sfx/abyssal_inkmaw/inkmaw_ink_drench-01.wav" if ci == 1 else "sfx/abyssal_inkmaw/inkmaw_ink_wash-01.wav",
            -12.2 + ci * 1.1, -0.10 if ci == 0 else (0.10 if ci == 2 else 0.0), 90, 9800, 0.90, 0.04, 0.24)
        cue(tc + 0.02, v_sfx / "enchant_shimmer.wav", -13.4 + ci * 1.2, 0.0, 280, 14500, 0.95, 0.03, 0.28)

    # 6 Accelerating Signature SDF Radial-Wave Transitions (synced to exact ib_8worlds_sweep_1080p60.mp4 frames!)
    ib_wave_cues = [
        ("sfx/abyssal_inkmaw/inkmaw_ink_wash-01.wav", -9.0, -0.14,  85, 10500),  # f=141 -> 02 Ink Wash
        ("sfx/events/event_scissors_snip-02.wav",     -8.6,  0.14, 220, 14500),  # f=235 -> 03 Collage
        (v_sfx / "impact_stone_big.wav",              -9.4, -0.12,  65, 11800),  # f=317 -> 04 Cubism
        ("sfx/minigames/bilge_flood-01.wav",          -9.4,  0.12,  70, 10000),  # f=389 -> 05 Frutiger Aero
        (v_sfx / "enchant_shimmer.wav",               -8.8, -0.10, 220, 15000),  # f=453 -> 06 Maximalism
        ("sfx/events/event_electric_zap-01.wav",      -8.4,  0.00, 180, 14500),  # f=510 -> 07 ANSI ASCII CRT
    ]
    for i, (wf, (sp, gdb, pan, hpf, lpf)) in enumerate(zip(IB_WAVE_FRAMES, ib_wave_cues)):
        tw = T_PORTAL_IB_END + wf / 60.0
        cue(tw - 0.015, v_sfx / "enchant_whoosh.wav", -12.2, pan * 0.6, 140, 13000, 0.58, 0.004, 0.14)
        cue(tw + 0.015, sp, gdb, pan, hpf, lpf, 0.78, 0.002, 0.16)

    # 6-BLADE OPTICAL SLR SHUTTER SNAP @ 120B (70.938s) -> REAL GPU APERTURE WAVE @ f=594 (71.426s)!
    cue(T_IB_6WORLDS_END + 0.12, "sfx/events/event_scissors_snip-01.wav", -5.2, 0.0, 240, 15000, 0.42, 0.001, 0.05)
    cue(T_IB_SHUTTER_END - 0.012, "sfx/cave_god/toss_impact.mp3", -7.4, 0.0, 28, 4200, 1.95, 0.001, 0.35)
    cue(T_IB_SHUTTER_END + 0.04, "sfx/minigames/bilge_flood-01.wav", -12.0, 0.0, 50, 6200, 2.20, 0.15, 0.55)
    cue(T0 + 126.0 * BEAT - 0.010, "sfx/cave_god/anger_roar.mp3", -14.8, 0.0, 65, 3400, 1.50, 0.06, 0.40)

    # Portal #6: Whip-pan Map Top -> Sun & Moon Boss Emblem (75.644 -> 77.997s)
    cue(T_IB_REALISM_END + 0.18, v_sfx / "map_open.wav", -9.0, 0.0, 130, 13000, 0.70, 0.003, 0.12)
    cue(T_IB_REALISM_END + 0.72, v_sfx / "map_select.wav", -5.6, -0.18, 120, 14000, 0.85, 0.002, 0.12)
    cue(T_PORTAL_SM_END - 0.30, v_sfx / "wipe_map.wav", -7.4, 0.0, 100, 13000, 0.55, 0.005, 0.10)

    # BOSS II — SUN & MOON -> SOLUNAR AUTHENTIC 60FPS ENTRANCES (77.997 -> 102.115s)
    # ① 月的登场 (77.997 -> 83.879s = 10B): starry ocean -> 3D Moon emergence -> silver zenith crest
    cue(T_PORTAL_SM_END - 0.01, "sfx/minigames/cauldron_gong-01.wav", -8.4, 0.0, 60, 12500, 2.40, 0.002, 0.35)
    cue(T_PORTAL_SM_END + 0.40, "sfx/minigames/bilge_flood-01.wav", -11.4, 0.0, 55, 7800, 2.80, 0.35, 0.65)
    cue(T_PORTAL_SM_END + 0.55, v_sfx / "enchant_shimmer.wav", -10.6, 0.0, 320, 15000, 2.50, 0.18, 0.55)
    cue(T_PORTAL_SM_END + 3.25, v_sfx / "bell_bowl.wav", -10.8, 0.0, 160, 12500, 2.40, 0.02, 0.65)

    # ② 日的登场 (83.879 -> 90.938s = 12B): pre-dawn warm shafts -> colossal 3D Sun bursting from ocean
    cue(T_SM_MOON_END - 0.02, v_sfx / "enchant_whoosh.wav", -9.8, 0.0, 110, 12500, 1.15, 0.02, 0.25)
    cue(T_SM_MOON_END + 1.30, "sfx/origin_fogmog/origin_fogmog_summon-01.wav", -11.8, 0.0, 42, 5200, 3.20, 0.90, 0.45)
    cue(T_SM_MOON_END + 1.50, v_sfx / "enchant_shimmer.wav", -11.2, 0.0, 240, 14500, 2.60, 0.25, 0.55)
    cue(T_SM_MOON_END + 4.45, "sfx/minigames/cauldron_gong-01.wav", -8.6, 0.0, 55, 12800, 2.60, 0.004, 0.45)
    cue(T_SM_MOON_END + 4.48, "sfx/cave_god/toss_impact.mp3", -10.2, 0.0, 30, 4600, 1.60, 0.003, 0.35)

    # ③ 二者的合体 (90.938 -> 102.115s = 19B): warning -> slow-mo convergence -> DIAMOND RING @ 99.174s (-9.7 dB PEAK!)
    cue(T_SM_SUN_END + 0.02, "sfx/the_legacy/HeartBeat_1.ogg", -9.8, 0.0, 28, 1600, 1.10, 0.01, 0.20)
    cue(T_SM_SUN_END + 1.75, "sfx/origin_fogmog/origin_fogmog_summon-01.wav", -12.6, 0.0, 38, 4200, 4.80, 1.20, 0.40)
    cue(T_SM_SUN_END + 4.20, "sfx/the_legacy/HeartBeat_1.ogg", -9.2, 0.0, 28, 1800, 0.95, 0.01, 0.15)
    cue(T_SM_DR_PEAK - 0.62, v_sfx / "bell_tingsha.wav", -9.0, 0.0, 520, 15000, 1.10, 0.005, 0.28)
    # Blinding Diamond Ring Totality Detonation right on 168B (-9.7 dB absolute orchestral peak)!
    cue(T_SM_DR_PEAK - 0.015, "sfx/minigames/cauldron_gong-01.wav", -6.4, 0.0, 48, 13800, None, 0.002, 0.45)
    cue(T_SM_DR_PEAK - 0.018, "sfx/cave_god/toss_impact.mp3", -7.2, 0.0, 26, 4800, 2.20, 0.001, 0.40)
    cue(T_SM_DR_PEAK + 0.010, v_sfx / "enchant_shimmer.wav", -8.8, 0.0, 260, 15000, 2.60, 0.004, 0.50)

    # 60FPS DIAGONAL SLASH DUAL-BOSS FINALE (102.115 -> 103.879s = 3B = 1.765s)
    cue(T_SM_FUSION_END - 0.010, v_sfx / "regent_slash.wav", -7.2, 0.0, 200, 15000, 0.72, 0.001, 0.14)
    cue(T_SM_FUSION_END - 0.012, v_sfx / "cavegod_slam.wav", -7.6, 0.0, 38, 11000, 0.95, 0.001, 0.20)
    cue(T_SM_FUSION_END + 0.25, "sfx/origin_fogmog/origin_fogmog_summon-01.wav", -11.5, 0.0, 50, 7000, 1.55, 0.75, 0.08)

    # BOSS FINALE CLIFF DROP-OUT -> COMPACT 6s LIVE SETTINGS PAGE SHOWCASE (103.879 -> 109.762s = 10B!)
    cue(T_SPLIT_END - 0.012, "sfx/minigames/cauldron_gong-01.wav", -7.6, 0.0, 52, 13000, 2.80, 0.002, 0.45)
    cue(T_SPLIT_END - 0.018, "sfx/cave_god/toss_impact.mp3", -8.8, 0.0, 28, 4600, 1.90, 0.002, 0.40)
    # Crisp tactile UI feedback synced to live settings_showcase_1080p60.mp4 interactions!
    ts_cfg = T_SPLIT_END
    cue(ts_cfg + 0.14, v_sfx / "deck_open.wav", -10.4, 0.0, 180, 14000, 0.55, 0.004, 0.12)
    cue(ts_cfg + 42.0 / 60.0, v_sfx / "epoch_click.wav", -8.2, 0.12, 260, 15000, 0.25, 0.001, 0.05)   # 手机模式 ON
    cue(ts_cfg + 76.0 / 60.0, v_sfx / "epoch_click.wav", -8.0, 0.12, 260, 15000, 0.25, 0.001, 0.05)   # 低性能模式 ON
    cue(ts_cfg + 120.0 / 60.0, v_sfx / "map_select.wav", -8.6, 0.0, 180, 14000, 0.45, 0.002, 0.10)    # -> Tab 1 遭遇
    cue(ts_cfg + 156.0 / 60.0, v_sfx / "relic_activate.wav", -9.6, 0.0, 220, 14500, 0.55, 0.002, 0.12) # Tuning popup open
    for tk in (166, 178, 190, 204, 216):
        cue(ts_cfg + tk / 60.0, v_sfx / "ui_hover.wav", -11.4, -0.08 if tk % 2 == 0 else 0.08, 320, 15000, 0.16, 0.001, 0.04)
    cue(ts_cfg + 222.0 / 60.0, v_sfx / "epoch_click.wav", -8.0, 0.0, 260, 15000, 0.25, 0.001, 0.05)   # 必定遭遇 ON
    cue(ts_cfg + 250.0 / 60.0, v_sfx / "map_select.wav", -8.6, 0.0, 180, 14000, 0.45, 0.002, 0.10)    # -> Tab 3 事件
    cue(ts_cfg + 308.0 / 60.0, v_sfx / "epoch_click.wav", -8.8, -0.10, 260, 15000, 0.24, 0.001, 0.05) # Sample toggle

    # GRAND FINALE END CARD @ 186B (109.762s) + FINAL STINGER @ 190B (112.115s)!
    cue(T_SETTINGS_END - 0.012, "sfx/minigames/cauldron_gong-01.wav", -6.8, 0.0, 50, 13500, None, 0.002, 0.45)
    cue(T_SETTINGS_END - 0.018, "sfx/cave_god/toss_impact.mp3", -8.2, 0.0, 28, 4600, 2.20, 0.002, 0.45)
    cue(T_SETTINGS_END + 0.04, v_sfx / "logo_echo.wav", -11.0, 0.0, 90, 13500, 2.80, 0.006, 0.45)
    cue(T_END_STINGER - 0.01, v_sfx / "enchant_shimmer.wav", -9.6, 0.0, 220, 15000, 2.40, 0.005, 0.45)
    cue(T_END_STINGER + 0.02, v_sfx / "bell_tingsha.wav", -10.8, 0.0, 480, 15000, 2.20, 0.005, 0.45)

    # Sum buses with clean headroom + smooth exact-zero silence tail
    raw_mix = (music_bus + sfx_bus) * db_to_lin(-1.6)
    tail_s = int(round(1.40 * SR))
    raw_mix[-tail_s:] *= cosine_fade_out(tail_s, 1.5)[:, None]
    raw_mix[-128:] = 0.0

    assert not np.isnan(raw_mix).any() and not np.isinf(raw_mix).any()
    peak_raw = float(np.max(np.abs(raw_mix)))
    rms_raw = float(np.sqrt(np.mean(raw_mix ** 2)))
    mono_corr = float(np.corrcoef(raw_mix[:, 0], raw_mix[:, 1])[0, 1])
    print(f"Full raw bus: peak={20*math.log10(peak_raw+1e-12):.2f} dBFS  "
          f"rms={20*math.log10(rms_raw+1e-12):.2f} dBFS  L/R corr={mono_corr:+.3f}")
    if peak_raw >= 0.94:
        sc = 0.86 / peak_raw
        raw_mix *= sc
        print(f"Headroom trim: {20*math.log10(sc):.2f} dB")

    raw_wav = out_dir / "v3_trailer_full_audio_raw_f32.wav"
    master_wav = out_dir / "v3_trailer_full_audio_master.wav"
    write_wav_f32(raw_wav, raw_mix)
    ln = run_two_pass_loudnorm_full(raw_wav, master_wav, target_i=-16.2, target_tp=-1.0, target_lra=12.0)
    print("Two-pass loudnorm pass2:", json.dumps(ln["pass2"], indent=2))
    print("\nEBUR128 decoded full master summary:\n" + measure_ebur128(master_wav))

    # Temporary audition MP3s of Boss Finale transitions (removed before delivery!)
    for tag, ss, dur in [
        ("full_boss1_shutter", 60.5, 16.0),
        ("full_boss2_barrage_end", 97.5, 18.5),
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
