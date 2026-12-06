#!/usr/bin/env python3
"""
STS2_Things (尖塔：琐事) v3.0.0 Trailer — v4 Hybrid BGM Score & Lossless Video Remux (116.000s).

Combines the high-energy `promo_v2` / `promo_v6` vanilla orchestral formula with v3.0.0's
brand-new adaptive dual-boss original scores, preserving the bit-exact 1080p60 BT.709 video
stream from `sts2_things_v3_0_0_trailer_final_1080p60.mp4` (`-c:v copy`, original kept intact!):

  - 0.000 ->  5.056s (Intro):    `menu_update_amb` -> `menu_intro_1` + `promo_v2` chain shatter / bell
  - 5.056 -> 57.997s (Act I-V):  Vanilla `Kaiser Crab` (`kc_p1_sum` / `kc_p2_sum`) stretched via
                                 `librubberband` (190 -> 204.0 BPM, +7.37%, pitch preserved, exact 2:1
                                 lock to 102.0 BPM cuts!) + phrase escalation (36 -> 26 -> 28 -> 40 -> 36)
                                 + half-beat stutter fills + `promo_v2` war-drum groove + sidechain ducking
                                 + warm LPF Rest-Site breath (`journey_corridor_explore`) + 6-hit snare roll
  - 57.997 -> 75.644s (Boss I):  Native 109.76 BPM (0% stretch!) 《想象之兽》 8-form sample-locked morph
                                 (Bar 26 `t_loop=56.854s`, ZERO ridge splices!): Starry corridor bloom
                                 -> live equal-power 0.14s crossfades on every exact GPU SDF radial wave
                                 (`inkwash -> collage -> picasso -> aero -> maximalist -> ascii`)
                                 -> 6-blade SLR shutter vacuum duck -> `realism` solo cello climax!
  - 75.644 -> 103.879s (Boss II): Native 97.6 BPM (0% stretch!) 《日 · 月 · 明》 3-phase adaptive score:
                                 `boss_theme` (intro -> P1 Moon) -> `dawn_hold` -> `sunrise_transit` (2.795s
                                 landing dead-on 88.33s Sun burst!) -> `sun_loop` -> `syzygy_hold` (tail-locked
                                 crescendo) -> `eclipse_loop[0]` (-16.1 dB uncut drop on 99.174s Diamond Ring!)
  - 103.879 -> 109.762s (Config): Copyright-safe `journey_corridor_explore` + 2-layer tactile UI clicks
  - 109.762 -> 116.000s (Outro):  Authentic vanilla `boss_defeat_stinger` (fanfare peaks @ 112.115s!)

Mastering: 64-bit float summing with headroom + two-pass PURE LINEAR EBU R128 `loudnorm`
(target -15.5 LUFS-I, auto-relaxing in 0.3 LU steps only if linear fallback triggers, TP <= -1.0 dBTP).
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import re
import subprocess
import sys
from pathlib import Path

import numpy as np
from scipy.signal import butter, sosfilt

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from build_v3_0_0_trailer_part1_audio import (  # noqa: E402
    BAR,
    BEAT,
    CHANNELS,
    EVT_STAMP_HIT,
    EVT_WRAP_START,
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
from build_v3_0_0_trailer_full_audio import (  # noqa: E402
    FULL_DURATION_SEC,
    FULL_TOTAL_SAMPLES,
    IB_CORRUPT_PEAKS,
    IB_WAVE_FRAMES,
    T_END_STINGER,
    T_IB_6WORLDS_END,
    T_IB_REALISM_END,
    T_IB_SHUTTER_END,
    T_IB_STARRY_END,
    T_PORTAL_IB_END,
    T_PORTAL_SM_END,
    T_SETTINGS_END,
    T_SM_DR_PEAK,
    T_SM_FUSION_END,
    T_SM_MOON_END,
    T_SM_SUN_END,
    T_SPLIT_END,
)

WORKSPACE = Path(r"d:\Things\Things-Workspace")
REPO = WORKSPACE / "STS2_Things"
PROMO_AUDIO = WORKSPACE / "promo_v2/assets/audio"
PROMO_STEMS = PROMO_AUDIO / "stems"
PROMO_SFX = PROMO_AUDIO / "sfx"
DEFAULT_CACHE = Path(r"C:\Users\adner\.gemini\antigravity\brain\0cf8d1d9-e8df-459e-8241-4259b29237be\scratch")

# Kaiser Crab pitch-preserved tempo lock: 190.0 BPM -> 204.0 BPM (+7.368%, exact 2:1 vs 102.0 BPM!)
KC_RATIO = 204.0 / 190.0
KC_P1_D0 = 0.6485 / KC_RATIO
KC_P2_D0 = 0.6478 / KC_RATIO
KC_BAR_S = (60.0 / 190.0 * 3.0) / KC_RATIO  # 0.88235294s = 1.5 * BEAT (102 BPM)
KC_BEAT_S = (60.0 / 190.0) / KC_RATIO       # 0.29411765s = 0.5 * BEAT (102 BPM)

# Imagination Beast native loop framing (62 bars = 6,507,560 frames @ 48kHz, ZERO stretch!)
IB_INTRO_FRAMES = 433580
IB_LOOP_FRAMES = 6507560
IB_BAR_S = (IB_LOOP_FRAMES / float(SR)) / 62.0  # 2.18668011s
IB_ANCHOR_BAR = 26                              # t_loop = 56.8537s (zero ridge splices in [53.3..71.5s]!)


# ---------------------------------------------------------------------------
# DSP helpers (64-bit float, zero clicks)
# ---------------------------------------------------------------------------
def lp_f64(x: np.ndarray, hz: float, order: int = 3) -> np.ndarray:
    if len(x) < 24 or hz >= SR * 0.48:
        return x.copy()
    sos = butter(order, max(25.0, hz), fs=SR, btype="low", output="sos")
    return sosfilt(sos, x, axis=0)


def hp_f64(x: np.ndarray, hz: float, order: int = 2) -> np.ndarray:
    if len(x) < 24 or hz <= 5.0:
        return x.copy()
    sos = butter(order, min(hz, SR * 0.45), fs=SR, btype="high", output="sos")
    return sosfilt(sos, x, axis=0)


def resample_len_f64(x: np.ndarray, target_len: int) -> np.ndarray:
    if len(x) == 0 or target_len <= 0:
        return np.zeros((max(0, target_len), CHANNELS), dtype=np.float64)
    if len(x) == target_len:
        return x.copy()
    idx = np.linspace(0.0, len(x) - 1.0, target_len)
    base = np.arange(len(x), dtype=np.float64)
    return np.stack([np.interp(idx, base, x[:, c]) for c in range(CHANNELS)], axis=1)


def cut_decay_f64(x: np.ndarray, dur_s: float, power: float = 1.8) -> np.ndarray:
    n = min(len(x), int(round(dur_s * SR)))
    if n <= 0:
        return np.zeros((0, CHANNELS), dtype=np.float64)
    out = x[:n].copy()
    out *= (np.linspace(1.0, 0.0, n, dtype=np.float64) ** power)[:, None]
    return out


def rms_db_f64(x: np.ndarray) -> float:
    if len(x) == 0:
        return -120.0
    return 20.0 * math.log10(float(np.sqrt(np.mean(x * x)) + 1e-12))


def scale_to_rms_db(x: np.ndarray, target_db: float) -> np.ndarray:
    return x * db_to_lin(target_db - rms_db_f64(x))


def fade_eqpow(x: np.ndarray, fi_s: float = 0.015, fo_s: float = 0.020) -> np.ndarray:
    y = x.copy()
    n = len(y)
    fi = min(n, int(round(fi_s * SR)))
    fo = min(n, int(round(fo_s * SR)))
    if fi > 1:
        y[:fi] *= np.sin(np.linspace(0.0, math.pi * 0.5, fi))[:, None]
    if fo > 1:
        y[-fo:] *= np.cos(np.linspace(0.0, math.pi * 0.5, fo))[:, None]
    return y


def loop_slice_f64(stem: np.ndarray, start_s: float, dur_s: float, xf_s: float = 0.05) -> np.ndarray:
    n_need = max(1, int(round(dur_s * SR)))
    i0 = int(round(start_s * SR)) % max(1, len(stem))
    chunk = stem[i0:].copy()
    xf = min(int(round(xf_s * SR)), len(stem) // 4)
    while len(chunk) < n_need + xf:
        nxt = stem.copy()
        if len(chunk) > xf > 1:
            t = np.linspace(0.0, math.pi * 0.5, xf)[:, None]
            ov = chunk[-xf:] * np.cos(t) + nxt[:xf] * np.sin(t)
            chunk = np.concatenate([chunk[:-xf], ov, nxt[xf:]], axis=0)
        else:
            chunk = np.concatenate([chunk, nxt], axis=0)
    return chunk[:n_need].copy()


def apply_half_beat_stutters_f64(x: np.ndarray, offsets_s: list[float], half_dur_s: float) -> np.ndarray:
    """Signature promo_v2 / promo_v6 half-beat stutter turnaround fill (click-free 3ms micro-ramps)."""
    y = x.copy()
    hlen = int(round(half_dur_s * SR))
    mf = max(16, int(round(0.003 * SR)))
    for off in offsets_s:
        a = int(round(off * SR))
        if a >= 0 and a + 2 * hlen <= len(y):
            sl = y[a : a + hlen].copy()
            sl[:mf] *= np.linspace(0.0, 1.0, mf)[:, None]
            sl[-mf:] *= np.linspace(1.0, 0.0, mf)[:, None]
            y[a : a + 2 * hlen] = np.concatenate([sl, sl], axis=0)
    return y


def put_aligned(bus: np.ndarray, clip: np.ndarray, t_sec: float, gain_db: float = 0.0,
                align_onset: bool = False, pan: float = 0.0) -> None:
    if len(clip) == 0:
        return
    y = clip * db_to_lin(gain_db)
    if abs(pan) > 1e-4:
        ang = (pan + 1.0) * math.pi * 0.25
        y = y.copy()
        y[:, 0] *= math.cos(ang) * math.sqrt(2.0)
        y[:, 1] *= math.sin(ang) * math.sqrt(2.0)
    i0 = int(round(t_sec * SR))
    if align_onset and len(y) > 256:
        lim = min(len(y), int(0.5 * SR))
        env = np.convolve(np.abs(y[:lim]).mean(axis=1), np.ones(192) / 192.0, mode="same")
        mx = float(env.max())
        if mx > 1e-6:
            i0 -= int(np.argmax(env > mx * 0.45))
    if i0 < 0:
        if -i0 >= len(y):
            return
        y = y[-i0:]
        i0 = 0
    ln = min(len(y), len(bus) - i0)
    if ln > 0:
        bus[i0 : i0 + ln] += y[:ln]


def apply_time_varying_lpf(x: np.ndarray, keyframes: list[tuple[float, float]]) -> np.ndarray:
    """Smooth log-spaced multiband crossfade LPF sweep for musical in-game blooms (zero zip noise)."""
    freqs = sorted(set(f for _, f in keyframes if f < 19500.0))
    if not freqs:
        return x.copy()
    bands = [lp_f64(x, f, order=2) for f in freqs] + [x]
    band_log = np.array([math.log2(f) for f in freqs] + [math.log2(20000.0)], dtype=np.float64)
    ts = np.arange(len(x), dtype=np.float64) / float(SR)
    kt = np.array([k[0] for k in keyframes], dtype=np.float64)
    kf = np.array([math.log2(max(80.0, min(20000.0, k[1]))) for k in keyframes], dtype=np.float64)
    curve = np.interp(ts, kt, kf)
    out = np.zeros_like(x)
    for bi in range(len(bands) - 1):
        lo, hi = band_log[bi], band_log[bi + 1]
        if bi == 0:
            m_low = curve <= lo
            if np.any(m_low):
                out[m_low] += bands[0][m_low]
        mask = (curve > lo) & (curve <= hi)
        if np.any(mask):
            u = ((curve[mask] - lo) / max(1e-6, hi - lo))[:, None]
            out[mask] += bands[bi][mask] * (1.0 - u) + bands[bi + 1][mask] * u
    m_hi = curve > band_log[-1]
    if np.any(m_hi):
        out[m_hi] += bands[-1][m_hi]
    return out


def ensure_stretched_kc(cache_dir: Path) -> tuple[Path, Path]:
    cache_dir.mkdir(parents=True, exist_ok=True)
    outs = []
    for tag in ("kc_p1", "kc_p2"):
        dst = cache_dir / f"{tag}_204bpm.wav"
        if not dst.is_file() or dst.stat().st_size < 1_000_000:
            src = PROMO_STEMS / f"{tag}_sum.wav"
            print(f"[rubberband] Stretching {src.name} 190 -> 204 BPM (+7.37%, pitch=1.0)...")
            subprocess.run([
                "ffmpeg", "-y", "-v", "error", "-i", str(src),
                "-af", f"rubberband=tempo={KC_RATIO:.16f}:pitch=1.0:transients=crisp:detector=compound:phase=laminar:pitchq=quality",
                "-ar", str(SR), "-ac", "2", "-c:a", "pcm_f32le", str(dst),
            ], check=True)
        outs.append(dst)
    return outs[0], outs[1]


def run_linear_loudnorm(raw_wav: Path, master_wav: Path, start_i: float = -15.4,
                        target_tp: float = -1.0, target_lra: float = 11.5) -> dict:
    """Two-pass pure LINEAR loudnorm (automatically relaxes by 0.3 LU if dynamic fallback occurs)."""
    target_i = start_i
    for attempt in range(5):
        r1 = subprocess.run([
            "ffmpeg", "-v", "info", "-i", str(raw_wav),
            "-af", f"loudnorm=I={target_i:.2f}:TP={target_tp:.2f}:LRA={target_lra:.1f}:print_format=json",
            "-f", "null", "-",
        ], stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, check=True)
        m = re.search(r'\{[^{}]*"input_i"[^{}]*\}', r1.stderr, re.S)
        assert m, f"loudnorm pass 1 missing JSON:\n{r1.stderr[-800:]}"
        s1 = json.loads(m.group(0))
        af = (
            f"loudnorm=I={target_i:.2f}:TP={target_tp:.2f}:LRA={target_lra:.1f}:"
            f"measured_I={s1['input_i']}:measured_LRA={s1['input_lra']}:"
            f"measured_TP={s1['input_tp']}:measured_thresh={s1['input_thresh']}:"
            f"offset={s1['target_offset']}:linear=true:print_format=json,"
            f"apad=whole_dur={FULL_DURATION_SEC},atrim=0:{FULL_DURATION_SEC}"
        )
        r2 = subprocess.run([
            "ffmpeg", "-y", "-v", "info", "-i", str(raw_wav),
            "-af", af, "-ar", str(SR), "-ac", "2", "-c:a", "pcm_s24le", str(master_wav),
        ], stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, check=True)
        m2 = re.search(r'\{[^{}]*"output_i"[^{}]*\}', r2.stderr, re.S)
        s2 = json.loads(m2.group(0)) if m2 else {}
        ntype = s2.get("normalization_type", "unknown")
        print(f"  loudnorm attempt {attempt+1}: target={target_i:.1f} -> out_I={s2.get('output_i')} out_TP={s2.get('output_tp')} LRA={s2.get('output_lra')} mode={ntype}")
        if ntype == "linear":
            return {"target_i": target_i, "pass1": s1, "pass2": s2}
        target_i -= 0.35
    return {"target_i": target_i, "pass1": s1, "pass2": s2}


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


# ---------------------------------------------------------------------------
# Diagnostic waveform + spectrogram + section LUFS board
# ---------------------------------------------------------------------------
def build_audit_plot(master_wav: Path, v3_wav: Path | None, out_png: Path, section_lufs: list[dict]) -> None:
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib import font_manager

    # Configure CJK font cleanly if present
    for fp in [
        WORKSPACE / "STS2-V111/fonts/SourceHanSerifSC-Bold.otf",
        Path("C:/Windows/Fonts/msyh.ttc"),
        Path("C:/Windows/Fonts/simhei.ttf"),
    ]:
        if fp.is_file():
            font_manager.fontManager.addfont(str(fp))
            plt.rcParams["font.sans-serif"] = [font_manager.FontProperties(fname=str(fp)).get_name()]
            break
    plt.rcParams["axes.unicode_minus"] = False

    y = decode_audio_f64(master_wav)
    mono = y.mean(axis=1)
    t_axis = np.linspace(0.0, len(mono) / SR, 2320)
    env = np.abs(mono[: (len(mono) // 2320) * 2320]).reshape(2320, -1)
    pk_env = env.max(axis=1)
    rms_env = np.sqrt(np.mean(env * env, axis=1))
    rms_db_curve = 20.0 * np.log10(rms_env + 1e-6)

    fig, axes = plt.subplots(3, 1, figsize=(16, 9.2), dpi=120, facecolor="#0e141c",
                             gridspec_kw={"height_ratios": [1.1, 1.35, 1.0]})
    fig.suptitle("STS2_Things v3.0.0 宣传片 — v4 混合旗舰配乐声学体检（116.000s / 48 kHz）",
                 color="#f4d078", fontsize=15, fontweight="bold", y=0.975)

    markers = [
        (0.0, "Intro", "#8ecae6"),
        (T_TITLE_END, "Map\nKC P1", "#f4c95d"),
        (T_PORTAL_MON_END, "16怪", "#f4c95d"),
        (T_PORTAL_ELI_END, "6精英\nKC P2", "#ff9f43"),
        (T_PORTAL_RST_END, "休息处\nLPF", "#64dfdf"),
        (T_PORTAL_EVT_END, "43事件\nP40", "#f4c95d"),
        (T_EVENTS_END, "38药水\nP36", "#a8dadc"),
        (T_POTIONS_END, "Boss I\n想象之兽8态", "#7aa2f7"),
        (T_IB_SHUTTER_END, "快门\n现实", "#e2e8f0"),
        (T_PORTAL_SM_END, "Boss II\n月", "#90e0ef"),
        (T_SM_MOON_END, "日", "#ffb703"),
        (T_SM_SUN_END, "合朔", "#fb8500"),
        (T_SM_DR_PEAK, "钻石环", "#ff4d6d"),
        (T_SPLIT_END, "配置页", "#80ed99"),
        (T_SETTINGS_END, "Stinger", "#ffd166"),
    ]

    # 1. Waveform + RMS
    ax0 = axes[0]
    ax0.set_facecolor("#121a24")
    ax0.fill_between(t_axis, -pk_env, pk_env, color="#4e88d4", alpha=0.55, label="Peak Envelope")
    ax0.fill_between(t_axis, -rms_env, rms_env, color="#f4c95d", alpha=0.75, label="RMS Envelope")
    ax0.set_ylim(-1.02, 1.02)
    ax0.set_xlim(0, FULL_DURATION_SEC)
    ax0.set_ylabel("Amplitude", color="#cfd8e3")
    ax0.tick_params(colors="#a9b7c6")
    ax0.grid(color="#243140", lw=0.6, alpha=0.7)
    for mt, ml, mc in markers:
        ax0.axvline(mt, color=mc, ls="--", lw=0.85, alpha=0.75)
        ax0.text(mt + 0.25, 0.94, ml, color=mc, fontsize=7.0, va="top", fontweight="bold")
    ax0.legend(loc="lower right", facecolor="#16202c", edgecolor="#3a4c60", labelcolor="#e2e8f0", fontsize=8)

    # 2. Log-freq spectrogram
    ax1 = axes[1]
    ax1.set_facecolor("#0b1016")
    ds = mono[::2]  # 24 kHz -> Nyquist 12 kHz crisp visual detail
    ax1.specgram(ds, NFFT=2048, Fs=SR // 2, noverlap=1024, cmap="magma", vmin=-92, vmax=-24)
    ax1.set_yscale("symlog", linthresh=180)
    ax1.set_ylim(30, 12000)
    ax1.set_xlim(0, FULL_DURATION_SEC)
    ax1.set_ylabel("Freq (Hz)", color="#cfd8e3")
    ax1.tick_params(colors="#a9b7c6")
    for mt, _, mc in markers:
        ax1.axvline(mt, color=mc, ls=":", lw=0.75, alpha=0.65)
    # Mark exact 6 GPU SDF wave morphs inside Boss I!
    for wf in IB_WAVE_FRAMES:
        ax1.axvline(T_PORTAL_IB_END + wf / 60.0, color="#ffffff", ls="-", lw=0.6, alpha=0.55)
    ax1.set_title("短时频谱图（白细线标出 Boss I 六道 GPU 径向波同拍风格切换点）", color="#cbd5e1", fontsize=10, pad=4)

    # 3. Section RMS / Momentary dBFS vs v3 old curve
    ax2 = axes[2]
    ax2.set_facecolor("#121a24")
    if v3_wav is not None and v3_wav.is_file():
        y3 = decode_audio_f64(v3_wav).mean(axis=1)
        e3 = np.abs(y3[: (len(y3) // 2320) * 2320]).reshape(2320, -1)
        r3_db = 20.0 * np.log10(np.sqrt(np.mean(e3 * e3, axis=1)) + 1e-6)
        ax2.plot(t_axis, np.clip(r3_db, -48, 0), color="#64748b", lw=0.9, alpha=0.65, label="旧版 v3 (abyssal_inkmaw)")
    ax2.plot(t_axis, np.clip(rms_db_curve, -48, 0), color="#f4c95d", lw=1.15, alpha=0.92, label="新版 v4 (Kaiser Crab + 8态想象之兽 + 3段日月明)")
    for sc in section_lufs:
        ax2.hlines(sc["rms_db"], sc["t0"], sc["t1"], colors="#38bdf8", lw=2.2, alpha=0.85)
    ax2.set_ylim(-40, -6)
    ax2.set_xlim(0, FULL_DURATION_SEC)
    ax2.set_xlabel("Time (seconds)", color="#cfd8e3")
    ax2.set_ylabel("RMS (dBFS)", color="#cfd8e3")
    ax2.tick_params(colors="#a9b7c6")
    ax2.grid(color="#243140", lw=0.6, alpha=0.7)
    ax2.legend(loc="lower right", facecolor="#16202c", edgecolor="#3a4c60", labelcolor="#e2e8f0", fontsize=8.5)
    for ax in axes:
        for sp in ax.spines.values():
            sp.set_color("#334155")

    plt.tight_layout(rect=[0.0, 0.0, 1.0, 0.955])
    out_png.parent.mkdir(parents=True, exist_ok=True)
    fig.savefig(out_png, facecolor=fig.get_facecolor())
    plt.close(fig)


# ---------------------------------------------------------------------------
# Main v4 Score Builder
# ---------------------------------------------------------------------------
def main() -> int:
    ap = argparse.ArgumentParser(description="Build v4 hybrid BGM score and remux v3.0.0 116s trailer.")
    ap.add_argument("--out-dir", default=str(REPO / "build/trailer"))
    ap.add_argument("--cache-dir", default=str(DEFAULT_CACHE))
    ap.add_argument("--skip-remux", action="store_true")
    ap.add_argument("--keep-audition", action="store_true")
    args = ap.parse_args()

    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    cache_dir = Path(args.cache_dir)

    kc_p1_path, kc_p2_path = ensure_stretched_kc(cache_dir)
    kc_p1 = decode_audio_f64(kc_p1_path)
    kc_p2 = decode_audio_f64(kc_p2_path)

    music_bus = np.zeros((FULL_TOTAL_SAMPLES, CHANNELS), dtype=np.float64)
    drum_bus = np.zeros((FULL_TOTAL_SAMPLES, CHANNELS), dtype=np.float64)
    sfx_bus = np.zeros((FULL_TOTAL_SAMPLES, CHANNELS), dtype=np.float64)
    ducks: list[tuple[float, float]] = []

    sfx_cache: dict[str, np.ndarray] = {}

    def load_sfx(path_or_rel: str | Path, peak_norm: bool = False) -> np.ndarray:
        p = Path(path_or_rel)
        if not p.is_absolute():
            p = REPO / p
        k = f"{p}|{peak_norm}"
        if k not in sfx_cache:
            arr = decode_audio_f64(p)
            if peak_norm:
                pk = float(np.abs(arr).max() + 1e-12)
                arr = arr / pk
            sfx_cache[k] = arr
        return sfx_cache[k].copy()

    def cue(t0: float, path: str | Path, gdb: float, pan: float = 0.0,
            hpf: float | None = None, lpf: float | None = None,
            md: float | None = None, fi: float = 0.002, fo: float = 0.08) -> None:
        mix_into(sfx_bus, load_sfx(path), t0, gdb, fade_in_sec=fi, fade_out_sec=fo,
                 pan=pan, max_dur_sec=md, hpf_hz=hpf, lpf_hz=lpf)

    # Authentic `promo_v2` / `promo_v6` STS2 war-drum kit!
    h1 = load_sfx(PROMO_SFX / "hit_heavy_1.wav", peak_norm=True)
    h2 = load_sfx(PROMO_SFX / "hit_heavy_2.wav", peak_norm=True)
    kick = cut_decay_f64(lp_f64(resample_len_f64(h1, int(len(h1) * 1.18)), 205.0), 0.28, 1.65)
    kick /= float(np.abs(kick).max() + 1e-12)
    snare = cut_decay_f64(hp_f64(load_sfx(PROMO_SFX / "hit_med_1.wav", peak_norm=True), 260.0), 0.22, 2.15)
    snare /= float(np.abs(snare).max() + 1e-12)
    taiko = cut_decay_f64(lp_f64(resample_len_f64(h2, int(len(h2) * 1.44)), 410.0), 0.48, 1.70)
    taiko /= float(np.abs(taiko).max() + 1e-12)
    tick = cut_decay_f64(hp_f64(load_sfx(PROMO_SFX / "ui_click.wav", peak_norm=True), 3400.0), 0.045, 2.10)
    tick /= float(np.abs(tick).max() + 1e-12)
    boom = cut_decay_f64(lp_f64(load_sfx(PROMO_SFX / "wg_stomp.wav", peak_norm=True), 235.0), 1.15, 1.55)
    boom /= float(np.abs(boom).max() + 1e-12)
    whoosh_cut = cut_decay_f64(load_sfx(PROMO_SFX / "block_gain.wav", peak_norm=True), 0.17, 1.75)

    def put_ui_click_2layer(t_s: float, gdb: float = -10.5, pan: float = 0.0) -> None:
        put_aligned(sfx_bus, load_sfx(PROMO_SFX / "ui_click.wav", True), t_s, gdb, align_onset=True, pan=pan)
        put_aligned(sfx_bus, load_sfx(PROMO_SFX / "ui_click_l2.wav", True), t_s + 0.008, gdb - 2.2, align_onset=True, pan=pan)

    def put_kc_segment(stem: np.ndarray, d0: float, phrase: float, t_a: float, t_b: float,
                       rms_target: float, *, fi_s: float = 0.025, fo_s: float = 0.035,
                       lp_sweep: tuple[float, float] | None = None,
                       lp_first_s: float = 0.0, lp_first_hz: float = 1750.0,
                       stutter_from_end_beats: list[float] | None = None,
                       extra_tail_s: float = 0.0) -> None:
        dur = (t_b - t_a) + extra_tail_s
        src_start = d0 + phrase * 4.0 * KC_BAR_S
        seg = loop_slice_f64(stem, src_start, dur, xf_s=0.04)
        if lp_sweep is not None:
            seg = apply_time_varying_lpf(seg, [(0.0, lp_sweep[0]), (dur * 0.88, lp_sweep[1]), (dur, lp_sweep[1])])
        if lp_first_s > 0.01:
            n0 = min(len(seg), int(round(lp_first_s * SR)))
            seg[:n0] = lp_f64(seg[:n0], lp_first_hz, order=2) * 0.56 + seg[:n0] * 0.44
        if stutter_from_end_beats:
            offs = [(t_b - t_a) - b * BEAT for b in stutter_from_end_beats]
            seg = apply_half_beat_stutters_f64(seg, offs, half_dur_s=KC_BEAT_S * 0.5)
        seg = hp_f64(seg, 28.0)
        seg = scale_to_rms_db(seg, rms_target)
        seg = fade_eqpow(seg, fi_s=fi_s, fo_s=fo_s)
        put_aligned(music_bus, seg, t_a, 0.0)

    # =========================================================================
    # SECTION 1: INTRO (0.000 -> T_TITLE_END = 5.056s) — promo_v2 Signature Open!
    # =========================================================================
    amb_intro = loop_slice_f64(decode_audio_f64(PROMO_STEMS / "menu_update_amb.wav"), 1.0, T_TITLE_END + 0.55)
    menu_in = loop_slice_f64(decode_audio_f64(PROMO_STEMS / "menu_intro_1.wav"), 4.2, T_TITLE_END + 0.55)
    amb_intro = scale_to_rms_db(amb_intro, -24.5)
    menu_in = scale_to_rms_db(menu_in, -20.5)
    n_in = len(amb_intro)
    n_slam = int(round(T0 * SR))
    intro_mix = amb_intro.copy()
    intro_mix[:n_slam] = lp_f64(amb_intro[:n_slam], 950.0) * 0.85
    swell = np.linspace(0.32, 1.08, n_in - n_slam)[:, None]
    intro_mix[n_slam:] = amb_intro[n_slam:] * 0.36 + menu_in[: n_in - n_slam] * swell
    intro_mix = fade_eqpow(hp_f64(intro_mix, 28.0), fi_s=0.08, fo_s=0.45)
    put_aligned(music_bus, intro_mix, 0.0, 0.0)

    # Signature promo_v2 chain shatter + gong + logo echo on Title Slam (T0 = 0.350s)!
    put_aligned(sfx_bus, cut_decay_f64(load_sfx(PROMO_SFX / "chain_windup.wav", True), 0.30, 1.0), 0.04, -15.5)
    put_aligned(sfx_bus, load_sfx(PROMO_SFX / "chain_break.wav", True), T0, -10.8, align_onset=True)
    put_aligned(sfx_bus, boom, T0, -10.2, align_onset=True)
    put_aligned(sfx_bus, cut_decay_f64(load_sfx(PROMO_SFX / "timeline_unlock.wav", True), 3.1, 1.4), T0 + 0.06, -16.5)
    put_aligned(sfx_bus, cut_decay_f64(load_sfx(PROMO_SFX / "bell_tingsha.wav", True), 1.8, 1.4), T0 + 0.05, -16.2)
    ducks.append((T0, 0.36))

    # =========================================================================
    # SECTION 2: FRONT HALF (5.056 -> 57.997s) — KAISER CRAB @ 204 BPM (2:1 Lock!)
    # =========================================================================
    # 2a. Act III Map Scroll + Portal #1 (5.056 -> 13.585s): kc_p1 Phrase 36 warm rising LP sweep!
    put_kc_segment(
        kc_p1, KC_P1_D0, 36.0, T_TITLE_END - 0.12, T_PORTAL_MON_END,
        rms_target=-19.4, fi_s=0.22, fo_s=0.06, lp_sweep=(1350.0, 19500.0),
        extra_tail_s=0.06,
    )
    # 2b. 16 Normal Monster Flashbacks (13.585 -> 22.997s): kc_p1 energetic Phrase 38 + half-beat stutter!
    put_kc_segment(
        kc_p1, KC_P1_D0, 38.0, T_PORTAL_MON_END, T_NORMALS_END,
        rms_target=-18.0, fi_s=0.025, fo_s=0.04,
        stutter_from_end_beats=[8.0, 1.0],
        extra_tail_s=0.04,
    )
    # 2c. Portal #2 into Elites (22.997 -> 24.468s): kc_p2 Phrase 26 filtered build!
    put_kc_segment(
        kc_p2, KC_P2_D0, 26.0, T_NORMALS_END, T_PORTAL_ELI_END,
        rms_target=-18.6, fi_s=0.03, fo_s=0.03, lp_sweep=(1800.0, 16000.0),
        extra_tail_s=0.04,
    )
    # 2d. 6 Elite Monster Flashbacks (24.468 -> 31.526s = EXACT 8 KC bars!): kc_p2 Phrase 28 PEAK!
    put_kc_segment(
        kc_p2, KC_P2_D0, 28.0, T_PORTAL_ELI_END, T_ELITES_END,
        rms_target=-16.9, fi_s=0.02, fo_s=0.08,
        stutter_from_end_beats=[6.0, 1.0],
        extra_tail_s=0.10,
    )
    # 2e. Dual Live Rest Sites (31.526 -> 41.526s): Mellow LPF Kaiser Crab bed + Act 3 Corridor Explore!
    put_kc_segment(
        kc_p1, KC_P1_D0, 12.0, T_ELITES_END, T_PORTAL_EVT_END,
        rms_target=-20.6, fi_s=0.14, fo_s=0.10, lp_sweep=(1900.0, 1400.0),
        extra_tail_s=0.08,
    )
    apply_envelope_dip(music_bus, T_PORTAL_RST_END - 0.55, T_PORTAL_RST_END + 0.25,
                       T_REST_END - 0.15, T_REST_END + 0.20, dip_db=-7.2)
    apply_warm_lowpass_blend(music_bus, T_PORTAL_RST_END - 0.45, T_PORTAL_RST_END + 0.25,
                             T_REST_END - 0.10, T_REST_END + 0.25, cutoff_hz=1250.0, wet_max=0.78)
    j_exp = decode_audio_f64(REPO / "music/journey/journey_corridor_explore.wav")
    rest_bed = scale_to_rms_db(
        hp_f64(lp_f64(loop_slice_f64(j_exp, 14.0, (T_PORTAL_EVT_END - T_PORTAL_RST_END) + 0.85), 8500.0), 85.0),
        -21.6,
    )
    put_aligned(music_bus, fade_eqpow(rest_bed, 0.70, 0.75), T_PORTAL_RST_END - 0.35, 0.0)

    # 2f. 43 Events Shuffle + 3D Kraft Parcel (41.526 -> 49.762s): kc_p2 Phrase 40 frantic montage!
    put_kc_segment(
        kc_p2, KC_P2_D0, 40.0, T_PORTAL_EVT_END, T_EVENTS_END,
        rms_target=-17.4, fi_s=0.04, fo_s=0.05, lp_first_s=0.45,
        stutter_from_end_beats=[4.5, 1.0],
        extra_tail_s=0.06,
    )
    # 2g. 38 Potions Wave Drop (49.762 -> 57.997s): kc_p2 Phrase 36 lively sparkle + clean cut to Boss I!
    put_kc_segment(
        kc_p2, KC_P2_D0, 36.0, T_EVENTS_END, T_POTIONS_END,
        rms_target=-17.8, fi_s=0.04, fo_s=0.38,
        stutter_from_end_beats=[2.0],
        extra_tail_s=0.38,
    )

    # =========================================================================
    # SECTION 2 DRUMS: promo_v2 Driving War-Drum Groove (locked to 102 BPM cuts!)
    # =========================================================================
    # Soft crisp ticking groove on Map Scroll
    t_cur = T_TITLE_END
    while t_cur < T_MAP_END - 0.05:
        put_aligned(drum_bus, tick, t_cur, -24.5, align_onset=True)
        put_aligned(drum_bus, tick, t_cur + BEAT * 0.5, -28.0, align_onset=True)
        if int(round((t_cur - T_TITLE_END) / BEAT)) % 2 == 0:
            put_aligned(drum_bus, kick, t_cur, -17.0, align_onset=True)
        t_cur += BEAT

    # Driving groove across 16 Normal Monster flashbacks (13.585 -> 22.997s)
    for i in range(16):
        tb = T_PORTAL_MON_END + i * BEAT
        put_aligned(drum_bus, kick, tb, -12.6 if i % 2 == 0 else -15.2, align_onset=True)
        ducks.append((tb, 0.16 if i % 2 == 0 else 0.10))
        if i % 2 == 1:
            put_aligned(drum_bus, snare, tb, -15.0, align_onset=True)
        put_aligned(drum_bus, tick, tb, -25.0, align_onset=True)
        put_aligned(drum_bus, tick, tb + BEAT * 0.5, -27.5, align_onset=True)
        put_aligned(sfx_bus, whoosh_cut, tb - 0.075, -25.5)

    # Thunderous groove across 6 Elite flashbacks (24.468 -> 31.526s, 12 beats)
    for i in range(12):
        tb = T_PORTAL_ELI_END + i * BEAT
        heavy = (i % 2 == 0)
        put_aligned(drum_bus, kick, tb, -10.8 if heavy else -13.6, align_onset=True)
        ducks.append((tb, 0.22 if heavy else 0.12))
        if not heavy:
            put_aligned(drum_bus, snare, tb, -12.8, align_onset=True)
            put_aligned(drum_bus, taiko, tb, -14.2, align_onset=True)
        else:
            put_aligned(sfx_bus, whoosh_cut, tb - 0.08, -23.5)
        put_aligned(drum_bus, tick, tb + BEAT * 0.5, -25.5, align_onset=True)

    # Light rhythmic pulse on Events + Potions + promo_v2 6-hit accelerating snare roll into Boss I!
    for i in range(14):
        tb = T_EVENTS_END + i * BEAT
        if i < 11:
            if i % 2 == 0:
                put_aligned(drum_bus, kick, tb, -15.5, align_onset=True)
                ducks.append((tb, 0.12))
            else:
                put_aligned(drum_bus, tick, tb, -25.0, align_onset=True)
    # 6-hit accelerating snare build roll across last 1.45s before T_POTIONS_END (57.997s)!
    roll_t0 = T_POTIONS_END - 1.50
    for k in range(6):
        put_aligned(drum_bus, snare, roll_t0 + k * 0.24, -20.5 + k * 1.55, align_onset=True)
    put_aligned(drum_bus, taiko, T_POTIONS_END - 0.02, -11.5, align_onset=True)

    # Major section drop booms (promo_v2 grammar)
    for bt, gdb in [
        (T_TITLE_END, -13.5),
        (T_PORTAL_MON_END, -11.8),
        (T_PORTAL_ELI_END, -10.2),
        (T_PORTAL_EVT_END, -12.0),
        (T_EVENTS_END, -12.8),
        (T_POTIONS_END, -9.8),
    ]:
        put_aligned(sfx_bus, boom, bt, gdb, align_onset=True)
        ducks.append((bt, 0.26))

    # =========================================================================
    # SECTION 3: BOSS I — 《想象之兽》 8-FORM SAMPLE-LOCKED REAL-TIME MORPH!
    # Native 109.76 BPM (0% vocoder stretch!), Bar 26 = 56.8537s @ T_PORTAL_IB_END!
    # =========================================================================
    ib_dir = REPO / "music/imagination_beast"
    ib_stems = {
        "starry":     decode_audio_f64(ib_dir / "imagination_beast_boss_theme.wav")[IB_INTRO_FRAMES:],
        "inkwash":    decode_audio_f64(ib_dir / "imagination_beast_inkwash.wav"),
        "collage":    decode_audio_f64(ib_dir / "imagination_beast_collage.wav"),
        "picasso":    decode_audio_f64(ib_dir / "imagination_beast_picasso.wav"),
        "aero":       decode_audio_f64(ib_dir / "imagination_beast_aero.wav"),
        "maximalist": decode_audio_f64(ib_dir / "imagination_beast_maximalist.wav"),
        "ascii":      decode_audio_f64(ib_dir / "imagination_beast_ascii.wav"),
        "realism":    decode_audio_f64(ib_dir / "imagination_beast_realism.wav"),
    }
    ib_t_start = T_POTIONS_END - 0.10
    ib_t_end = T_IB_REALISM_END + 0.55
    ib_dur = ib_t_end - ib_t_start
    ib_n = int(round(ib_dur * SR))
    # Anchor Bar 26 (56.8537s) dead-on T_PORTAL_IB_END (61.5265s) -> start at t_loop ~ 53.22s (zero splices!)
    ib_loop_t0 = IB_ANCHOR_BAR * IB_BAR_S - (T_PORTAL_IB_END - ib_t_start)
    assert ib_loop_t0 > 52.50, f"Unexpected IB start near realism splice: {ib_loop_t0:.3f}s"

    # Extract exact aligned slices for all 8 stems & normalize each inside the active window
    ib_slices: dict[str, np.ndarray] = {}
    for k, arr in ib_stems.items():
        sl = loop_slice_f64(arr, ib_loop_t0, ib_dur, xf_s=0.05)
        if k == "realism":
            target = -17.3
        elif k in ("maximalist", "ascii"):
            target = -15.9
        elif k == "starry":
            target = -16.9
        else:
            target = -16.6
        ib_slices[k] = scale_to_rms_db(hp_f64(sl, 28.0), target)

    # Exact GPU SDF radial wave switch times (relative to ib_t_start)
    style_schedule = [
        (0.0,                                                 "starry"),
        ((T_PORTAL_IB_END + IB_WAVE_FRAMES[0] / 60.0) - ib_t_start, "inkwash"),
        ((T_PORTAL_IB_END + IB_WAVE_FRAMES[1] / 60.0) - ib_t_start, "collage"),
        ((T_PORTAL_IB_END + IB_WAVE_FRAMES[2] / 60.0) - ib_t_start, "picasso"),
        ((T_PORTAL_IB_END + IB_WAVE_FRAMES[3] / 60.0) - ib_t_start, "aero"),
        ((T_PORTAL_IB_END + IB_WAVE_FRAMES[4] / 60.0) - ib_t_start, "maximalist"),
        ((T_PORTAL_IB_END + IB_WAVE_FRAMES[5] / 60.0) - ib_t_start, "ascii"),
        (T_IB_SHUTTER_END - ib_t_start,                             "realism"),
    ]
    # Build smooth equal-power sin/cos crossfade weights (0.14s on waves, 0.06s sharp optical snap into realism!)
    ib_mix = np.zeros((ib_n, CHANNELS), dtype=np.float64)
    ts_ib = np.arange(ib_n, dtype=np.float64) / float(SR)
    for si, (t_on, key) in enumerate(style_schedule):
        t_off = style_schedule[si + 1][0] if si + 1 < len(style_schedule) else ib_dur + 1.0
        xf_in = 0.0 if si == 0 else (0.06 if key == "realism" else 0.14)
        xf_out = 0.0 if si + 1 >= len(style_schedule) else (0.06 if style_schedule[si + 1][1] == "realism" else 0.14)
        w = np.zeros(ib_n, dtype=np.float64)
        if si == 0:
            w[ts_ib <= t_off - xf_out * 0.5] = 1.0
        else:
            a0, a1 = t_on - xf_in * 0.5, t_on + xf_in * 0.5
            m_in = (ts_ib >= a0) & (ts_ib < a1)
            w[m_in] = np.sin(((ts_ib[m_in] - a0) / max(1e-6, xf_in)) * math.pi * 0.5)
            b0 = t_off - xf_out * 0.5
            w[(ts_ib >= a1) & (ts_ib <= b0)] = 1.0
        if xf_out > 0:
            b0, b1 = t_off - xf_out * 0.5, t_off + xf_out * 0.5
            m_out = (ts_ib > b0) & (ts_ib <= b1)
            w[m_out] = np.cos(((ts_ib[m_out] - b0) / max(1e-6, xf_out)) * math.pi * 0.5)
        ib_mix += ib_slices[key] * w[:, None]

    # Mirror in-game `ImaginationBeastBossMusicController`: warm LPF bloom through Portal #5 & 3 oil corruption surges!
    r_p_end = T_PORTAL_IB_END - ib_t_start
    ib_mix = apply_time_varying_lpf(ib_mix, [
        (0.0, 680.0),
        (r_p_end - 0.15, 2200.0),
        (r_p_end + 0.06, 3200.0),
        (r_p_end + IB_CORRUPT_PEAKS[0] / 60.0, 4800.0),
        (r_p_end + IB_CORRUPT_PEAKS[1] / 60.0, 9600.0),
        (r_p_end + IB_CORRUPT_PEAKS[2] / 60.0, 20000.0),
        (ib_dur, 20000.0),
    ])
    # Slightly ease Portal #5 loudness so Boss I arrival slams harder
    g_ib = np.ones(ib_n, dtype=np.float64)
    mp = ts_ib < r_p_end
    g_ib[mp] = np.linspace(db_to_lin(-3.2), db_to_lin(-1.0), int(mp.sum()))
    ib_mix *= g_ib[:, None]
    ib_mix = fade_eqpow(ib_mix, fi_s=0.45, fo_s=0.65)
    put_aligned(music_bus, ib_mix, ib_t_start, 0.0)

    # Subtle pulsing weight on Starry arrival + Realism drop
    put_aligned(drum_bus, taiko, T_PORTAL_IB_END, -10.8, align_onset=True)
    put_aligned(sfx_bus, boom, T_IB_SHUTTER_END, -9.2, align_onset=True)

    # =========================================================================
    # SECTION 4: BOSS II — 《日 · 月 · 明》 TRUE 3-PHASE ADAPTIVE SCORE!
    # Native 97.6 BPM C minor (0% vocoder stretch!)
    # =========================================================================
    sm_dir = REPO / "music/sun_and_moon"
    sm_boss = decode_audio_f64(sm_dir / "sun_and_moon_boss_theme.wav")         # 59.94s (loop_begin = 961440 = 20.03s)
    sm_dawn = decode_audio_f64(sm_dir / "sun_and_moon_dawn_hold.wav")          # 8.25s
    sm_rise = decode_audio_f64(sm_dir / "sun_and_moon_sunrise_transit.wav")    # 2.795s
    sm_sun  = decode_audio_f64(sm_dir / "sun_and_moon_sun_loop.wav")           # 39.39s
    sm_syz  = decode_audio_f64(sm_dir / "sun_and_moon_syzygy_hold.wav")        # 9.757s
    sm_ecl  = decode_audio_f64(sm_dir / "sun_and_moon_eclipse_loop.wav")       # 29.51s (0.0s = -16.1 dB climax!)

    # 4a. Portal #6 + Phase I Moon Rise (75.644 -> 83.879s): exact native loop_begin (20.03s) lands on 77.997s!
    sm_p1_lead = T_PORTAL_SM_END - T_IB_REALISM_END  # 2.3529s
    sm_p1_dur = (T_SM_MOON_END - T_IB_REALISM_END) + 0.45
    sm_p1_src0 = (961440 / float(SR)) - sm_p1_lead   # 17.677s -> crosses 20.030s dead-on T_PORTAL_SM_END!
    sm_p1 = scale_to_rms_db(hp_f64(loop_slice_f64(sm_boss, sm_p1_src0, sm_p1_dur), 28.0), -17.6)
    put_aligned(music_bus, fade_eqpow(sm_p1, fi_s=0.65, fo_s=0.45), T_IB_REALISM_END, 0.0)

    # 4b. Phase II Dawn Hold (83.879 -> 85.535s) -> Sunrise Transit (85.535 -> 88.330s) -> Sun Loop (88.330 -> 90.938s)!
    t_sun_burst = T_SM_MOON_END + 4.45  # 88.3294s (exact colossal Sun ocean-burst gong!)
    rise_dur = len(sm_rise) / float(SR)  # 2.795s
    t_rise_start = t_sun_burst - rise_dur  # 85.534s

    dawn_seg = scale_to_rms_db(hp_f64(loop_slice_f64(sm_dawn, 0.0, (t_rise_start - T_SM_MOON_END) + 0.45), 30.0), -21.0)
    put_aligned(music_bus, fade_eqpow(dawn_seg, fi_s=0.40, fo_s=0.35), T_SM_MOON_END - 0.12, 0.0)

    rise_seg = scale_to_rms_db(hp_f64(sm_rise, 28.0), -18.5)
    put_aligned(music_bus, fade_eqpow(rise_seg, fi_s=0.22, fo_s=0.20), t_rise_start, 0.0)

    sun_seg = scale_to_rms_db(hp_f64(loop_slice_f64(sm_sun, 0.0, (T_SM_SUN_END - t_sun_burst) + 0.88), 28.0), -16.6)
    put_aligned(music_bus, fade_eqpow(sun_seg, fi_s=0.14, fo_s=0.78), t_sun_burst - 0.10, 0.0)
    put_aligned(drum_bus, taiko, t_sun_burst, -11.0, align_onset=True)

    def tighten_ms(x: np.ndarray, side_scale: float = 0.80) -> np.ndarray:
        mid = 0.5 * (x[:, 0] + x[:, 1])
        side = 0.5 * (x[:, 0] - x[:, 1]) * side_scale
        return np.stack([mid + side, mid - side], axis=1)

    # 4c. Phase III Eclipse Convergence: syzygy_hold TAIL-LOCKED into T_SM_DR_PEAK = 99.1735s!
    syz_need = T_SM_DR_PEAK - T_SM_SUN_END + 0.16  # slight lead overlap for velvety crossfade out of sun_loop
    syz_src0 = max(0.0, (len(sm_syz) / float(SR)) - syz_need)
    syz_seg = tighten_ms(hp_f64(sm_syz[int(round(syz_src0 * SR)):], 28.0), side_scale=0.76)
    syz_seg = scale_to_rms_db(syz_seg, -17.2)
    syz_seg *= np.linspace(db_to_lin(-1.4), db_to_lin(+1.2), len(syz_seg))[:, None]
    put_aligned(music_bus, fade_eqpow(syz_seg, fi_s=0.68, fo_s=0.06), T_SM_SUN_END - 0.16, 0.0)
    # Subtle warm low-end suspension cushion under the opening floating chord of syzygy_hold (90.9..95.4s)
    sub_pad = load_sfx("sfx/origin_fogmog/origin_fogmog_summon-01.wav")
    mix_into(music_bus, sub_pad, T_SM_SUN_END - 0.10, -18.5, fade_in_sec=0.85, fade_out_sec=1.10,
             max_dur_sec=4.6, hpf_hz=38.0, lpf_hz=260.0)

    # 4d. DIAMOND RING TOTALITY + DIAGONAL SLASH FINALE (99.1735 -> 103.8794s): UNCUT eclipse_loop[0]!
    ecl_dur = (T_SPLIT_END - T_SM_DR_PEAK) + 0.85  # 4.706s + 0.85s natural cliff tail
    ecl_seg = scale_to_rms_db(tighten_ms(hp_f64(sm_ecl[: int(round(ecl_dur * SR))], 26.0), side_scale=0.78), -15.1)
    # Sharp dramatic cliff cut at T_SPLIT_END (103.879s) with brief 0.72s warm decay
    n_hold = int(round((T_SPLIT_END - T_SM_DR_PEAK) * SR))
    n_tail = len(ecl_seg) - n_hold
    if n_tail > 1:
        ecl_seg[n_hold:] = lp_f64(ecl_seg[n_hold:], 2400.0) * (np.cos(np.linspace(0.0, math.pi * 0.5, n_tail)) ** 2.2)[:, None] * 0.58
    put_aligned(music_bus, fade_eqpow(ecl_seg, fi_s=0.012, fo_s=0.12), T_SM_DR_PEAK, 0.0)

    # Thunderous rhythmic war-drum impacts on Diamond Ring -> Diagonal Slash -> Cliff!
    for bt, gdb in [
        (T_SM_DR_PEAK, -8.8),
        (T_SM_DR_PEAK + 2.0 * BEAT, -11.5),
        (T_SM_DR_PEAK + 4.0 * BEAT, -10.8),
        (T_SM_FUSION_END, -8.6),
        (T_SM_FUSION_END + 1.0 * BEAT, -11.2),
        (T_SM_FUSION_END + 2.0 * BEAT, -10.4),
        (T_SPLIT_END, -8.4),
    ]:
        put_aligned(drum_bus, taiko, bt, gdb, align_onset=True)
        put_aligned(drum_bus, kick, bt, gdb - 1.5, align_onset=True)
        ducks.append((bt, 0.24))

    # =========================================================================
    # SECTION 5: SETTINGS EPILOGUE (103.879 -> 109.762s) & OUTRO STINGER (109.762 -> 116.000s)
    # =========================================================================
    cfg_dur = (T_SETTINGS_END - T_SPLIT_END) + 0.50
    cfg_bed = scale_to_rms_db(
        hp_f64(lp_f64(loop_slice_f64(j_exp, 46.0, cfg_dur), 10500.0), 65.0),
        -22.4,
    )
    put_aligned(music_bus, fade_eqpow(cfg_bed, fi_s=0.65, fo_s=0.55), T_SPLIT_END + 0.14, 0.0)

    # Authentic vanilla `promo_v2` Grand Finale `boss_defeat_stinger.wav` (peaks right on T_END_STINGER = 112.115s!)
    bd_raw = decode_audio_f64(PROMO_STEMS / "boss_defeat_stinger.wav")
    outro_dur = FULL_DURATION_SEC - T_SETTINGS_END  # 6.238s
    bd_clip = scale_to_rms_db(hp_f64(bd_raw[: int(round(outro_dur * SR))], 28.0), -17.1)
    bd_clip = fade_eqpow(bd_clip, fi_s=0.012, fo_s=1.65)
    put_aligned(music_bus, bd_clip, T_SETTINGS_END, 0.0)
    put_aligned(sfx_bus, boom, T_SETTINGS_END, -9.2, align_onset=True)
    ducks.append((T_SETTINGS_END, 0.28))

    # =========================================================================
    # DRAMATIC MICRO-BREATH ENVELOPE DIPS (before iconic hero hits!)
    # =========================================================================
    t_stamp = T_PORTAL_EVT_END + EVT_STAMP_HIT
    apply_envelope_dip(music_bus, t_stamp - 0.34, t_stamp - 0.16, t_stamp - 0.02, t_stamp + 0.05, dip_db=-7.2)
    apply_envelope_dip(music_bus, T_PORTAL_IB_END - 0.32, T_PORTAL_IB_END - 0.14, T_PORTAL_IB_END - 0.02, T_PORTAL_IB_END + 0.03, dip_db=-5.2)
    # 6-BLADE OPTICAL SLR SHUTTER VACUUM SILENCE BREATH (70.938 -> 71.426s) — MAXIMUM GOOSEBUMPS!
    apply_envelope_dip(music_bus, T_IB_6WORLDS_END - 0.08, T_IB_6WORLDS_END + 0.05, T_IB_SHUTTER_END - 0.05, T_IB_SHUTTER_END + 0.02, dip_db=-20.5)
    apply_envelope_dip(music_bus, T_SM_DR_PEAK - 0.24, T_SM_DR_PEAK - 0.10, T_SM_DR_PEAK - 0.015, T_SM_DR_PEAK + 0.015, dip_db=-5.8)

    # =========================================================================
    # COMPLETE LIVE SFX CUES (100% preserved from verified v3 final timeline!)
    # =========================================================================
    cue(T0 - 0.01, "sfx/minigames/cauldron_gong-01.wav", -10.5, 0.0, 60, 12500, None, 0.002, 0.30)
    cue(T0 - 0.02, "sfx/cave_god/toss_impact.mp3", -12.2, 0.0, 32, 4600, 1.80, 0.002, 0.35)
    cue(T0 + 0.02, PROMO_SFX / "logo_echo.wav", -12.8, 0.0, 90, 13000, 2.80, 0.004, 0.40)

    cue(T_TITLE_END - 0.02, PROMO_SFX / "map_open.wav", -8.8, 0.0, 120, 13500, 1.25, 0.002, 0.14)
    cue(T_TITLE_END + 0.12, "sfx/events/event_stone_door-01.wav", -14.8, -0.08, 60, 6500, 1.60, 0.01, 0.25)
    cue(T_TITLE_END + 1.60, PROMO_SFX / "map_draw.wav", -13.8, -0.15, 220, 11000, 0.85, 0.01, 0.18)

    cue(T_MAP_END + 0.18, PROMO_SFX / "map_select.wav", -7.8, -0.12, 140, 14000, 0.85, 0.002, 0.12)
    cue(T_PORTAL_MON_END - 0.30, PROMO_SFX / "wipe_map.wav", -9.0, 0.0, 120, 13000, 0.60, 0.005, 0.12)
    cue(T_PORTAL_MON_END - 0.02, PROMO_SFX / "battle_start.wav", -12.5, 0.0, 100, 12000, 1.10, 0.003, 0.20)

    normal_hits = [
        (PROMO_SFX / "regent_slash.wav",       -12.4, 220, 13000),
        (PROMO_SFX / "hit_med_1.wav",          -12.0, 120, 11500),
        (PROMO_SFX / "ironclad_slash.wav",     -12.6, 160, 12500),
        (PROMO_SFX / "epoch_click.wav",        -11.0, 260, 14000),
        (PROMO_SFX / "hit_heavy_1.wav",        -11.8,  80, 11000),
        (PROMO_SFX / "wipe_silent.wav",        -13.0, 180, 13000),
        (PROMO_SFX / "regent_slash.wav",       -12.2, 200, 13000),
        (PROMO_SFX / "impact_stone_1.wav",     -11.2,  75, 11500),
        (PROMO_SFX / "impact_armor_big.wav",   -12.4,  90, 12000),
        (PROMO_SFX / "card_impact_single.wav", -11.0, 180, 13500),
        (PROMO_SFX / "ironclad_slash.wav",     -12.4, 160, 12500),
        (PROMO_SFX / "hit_med_1.wav",          -12.0, 120, 12000),
        (PROMO_SFX / "wipe_ironclad.wav",      -12.8, 180, 13000),
        (PROMO_SFX / "regent_slash.wav",       -12.2, 220, 13500),
        (PROMO_SFX / "impact_slime.wav",       -12.0, 110, 11000),
        (PROMO_SFX / "hit_heavy_2.wav",        -11.0,  70, 12000),
    ]
    for i, (spath, gdb, hpf, lpf) in enumerate(normal_hits):
        cue(T_PORTAL_MON_END + (i + 0.5) * BEAT - 0.01, spath, gdb, -0.14 if i % 2 == 0 else 0.14, hpf, lpf, 0.40, 0.001, 0.07)

    cue(T_NORMALS_END + 0.18, PROMO_SFX / "map_select.wav", -7.4, 0.14, 130, 14000, 0.85, 0.002, 0.12)
    cue(T_PORTAL_ELI_END - 0.30, PROMO_SFX / "wipe_map.wav", -8.8, 0.0, 110, 13000, 0.60, 0.005, 0.12)
    cue(T_PORTAL_ELI_END - 0.02, "sfx/minigames/cauldron_gong-01.wav", -11.8, 0.0, 65, 11500, 1.80, 0.002, 0.30)

    elite_hits = [
        (PROMO_SFX / "cavegod_slam.wav",         -9.6,  45, 10500),
        (PROMO_SFX / "impact_stone_big.wav",    -10.0,  55, 11500),
        (PROMO_SFX / "ironclad_whirlwind.wav",  -10.6, 120, 13000),
        ("sfx/minigames/bilge_mine-01.wav",     -10.2,  42,  9500),
        ("sfx/monsters/train_car_wreck-01.wav", -10.0,  45, 10000),
        (PROMO_SFX / "wg_stomp.wav",             -9.4,  38, 10500),
    ]
    for i, (spath, gdb, hpf, lpf) in enumerate(elite_hits):
        th = T_PORTAL_ELI_END + (i * 2.0 + 1.0) * BEAT
        cue(th - 0.015, spath, gdb, 0.0, hpf, lpf, 0.82, 0.001, 0.14)
        cue(th - 0.005, PROMO_SFX / ("hit_heavy_1.wav" if i % 2 == 0 else "hit_heavy_2.wav"), -12.6, 0.0, 70, 12000, 0.45, 0.001, 0.08)
        ducks.append((th, 0.22))

    cue(T_ELITES_END + 0.18, PROMO_SFX / "map_select.wav", -8.6, 0.0, 140, 13000, 0.85, 0.002, 0.14)
    cue(T_PORTAL_RST_END - 0.05, PROMO_SFX / "bell_bowl.wav", -10.0, 0.0, 180, 12000, 2.80, 0.008, 0.65)
    cue(T_PORTAL_RST_END + 0.02, PROMO_SFX / "enchant_shimmer.wav", -13.8, 0.0, 320, 14000, 1.80, 0.02, 0.45)

    cue(T_REST_END + 0.18, PROMO_SFX / "map_select.wav", -7.6, 0.0, 140, 14000, 0.85, 0.002, 0.12)
    cue(T_PORTAL_EVT_END - 0.18, PROMO_SFX / "deck_open.wav", -8.8, 0.0, 180, 14000, 0.80, 0.003, 0.12)

    land_ts = event_card_land_times(43)
    for i, lt in enumerate(land_ts):
        frac = i / 42.0
        pan = -0.52 if (i % 2 == 0) else 0.52
        gdb = -12.0 - 4.4 * (frac ** 1.15)
        sp = PROMO_SFX / ("card_impact_single.wav" if i % 3 == 0 else ("card_slide.wav" if i % 3 == 1 else "epoch_click.wav"))
        if i < 24 or i % 2 == 0 or i == 42:
            cue(T_PORTAL_EVT_END + lt - 0.02, sp, gdb, pan, 260, 14500, 0.16, 0.001, 0.035)
        if i % 6 == 0:
            put_aligned(drum_bus, taiko, T_PORTAL_EVT_END + lt, -19.0 + frac * 3.5, align_onset=True)
    for fi, foff in enumerate((0.02, 0.28, 0.54, 0.80)):
        cue(T_PORTAL_EVT_END + EVT_WRAP_START + foff, PROMO_SFX / ("map_open.wav" if fi in (0, 2) else "card_stack.wav"),
            -10.6, -0.22 if fi == 2 else (0.22 if fi == 3 else 0.0), 180, 13000, 0.34, 0.004, 0.09)
    cue(T_PORTAL_EVT_END + EVT_WRAP_START + 1.08, PROMO_SFX / "chain_windup.wav", -14.0, 0.0, 500, 13500, 0.28, 0.005, 0.08)
    cue(t_stamp - 0.008, PROMO_SFX / "impact_stone_big.wav", -7.8, 0.0, 48, 11000, 0.90, 0.001, 0.20)
    cue(t_stamp - 0.004, PROMO_SFX / "relic_heavy.wav", -8.4, 0.0, 90, 13000, 0.70, 0.001, 0.14)
    cue(t_stamp + 0.010, PROMO_SFX / "bell_tingsha.wav", -13.0, 0.0, 600, 15000, 0.90, 0.002, 0.25)
    ducks.append((t_stamp, 0.30))

    tp = T_EVENTS_END
    cue(tp + 0.34, PROMO_SFX / "relic_heavy.wav", -7.2, 0.0, 70, 12000, 0.65, 0.001, 0.12)
    cue(tp + 0.35, PROMO_SFX / "bell_tingsha.wav", -8.6, 0.0, 450, 15000, 0.85, 0.001, 0.18)
    cue(tp + 0.67, PROMO_SFX / "gold_1.wav", -10.2, 0.0, 400, 15000, 0.35, 0.001, 0.08)
    for woff, wfile, wdb, wpan in [
        (1.26, "epoch_click.wav", -9.8, -0.25),
        (1.42, "gold_1.wav",     -10.2,  0.25),
        (1.58, "epoch_click.wav", -9.6, -0.45),
        (1.74, "gold_1.wav",     -10.0,  0.45),
        (1.90, "gold_many.wav",   -8.6,  0.00),
        (2.26, "relic_activate.wav", -9.4, 0.00),
    ]:
        cue(tp + woff, PROMO_SFX / wfile, wdb, wpan, 240, 14500, 0.85, 0.002, 0.14)
    cue(tp + 3.75, PROMO_SFX / "ui_hover.wav", -8.8,  0.15, 250, 14000, 0.30, 0.001, 0.06)
    cue(tp + 5.95, PROMO_SFX / "ui_hover.wav", -8.8, -0.15, 250, 14000, 0.30, 0.001, 0.06)

    # Portal #5 -> Boss I
    cue(T_POTIONS_END + 0.02, PROMO_SFX / "map_open.wav", -8.8, 0.0, 110, 13000, 1.15, 0.003, 0.16)
    cue(T_POTIONS_END + 0.40, "sfx/origin_fogmog/origin_fogmog_summon-01.wav", -13.8, 0.0, 45, 5800, 3.15, 1.45, 0.15)
    cue(T_POTIONS_END + 1.55, "sfx/the_legacy/HeartBeat_1.ogg", -11.5, 0.0, 28, 1800, 0.90, 0.01, 0.15)
    cue(T_POTIONS_END + 2.05, PROMO_SFX / "map_select.wav", -6.8, 0.18, 120, 14000, 0.90, 0.002, 0.12)
    cue(T_PORTAL_IB_END - 0.30, PROMO_SFX / "wipe_map.wav", -8.4, 0.0, 100, 13000, 0.55, 0.005, 0.10)

    cue(T_PORTAL_IB_END - 0.01, "sfx/minigames/cauldron_gong-01.wav", -9.2, 0.0, 58, 12500, None, 0.002, 0.30)
    cue(T_PORTAL_IB_END - 0.02, "sfx/cave_god/toss_impact.mp3", -11.0, 0.0, 32, 4600, 1.60, 0.002, 0.30)
    for ci, cf_pk in enumerate(IB_CORRUPT_PEAKS):
        tc = T_PORTAL_IB_END + cf_pk / 60.0
        cue(tc - 0.05, "sfx/abyssal_inkmaw/inkmaw_ink_drench-01.wav" if ci == 1 else "sfx/abyssal_inkmaw/inkmaw_ink_wash-01.wav",
            -13.6 + ci * 1.0, -0.10 if ci == 0 else (0.10 if ci == 2 else 0.0), 90, 9800, 0.85, 0.04, 0.24)
        cue(tc + 0.02, PROMO_SFX / "enchant_shimmer.wav", -14.8 + ci * 1.0, 0.0, 280, 14500, 0.90, 0.03, 0.28)

    # Slightly subtler wave SFX so the LIVE 8-FORM MUSIC MORPH takes center stage!
    ib_wave_cues = [
        ("sfx/abyssal_inkmaw/inkmaw_ink_wash-01.wav", -11.5, -0.14,  85, 10500),
        ("sfx/events/event_scissors_snip-02.wav",     -11.0,  0.14, 220, 14500),
        (PROMO_SFX / "impact_stone_big.wav",          -11.8, -0.12,  65, 11800),
        ("sfx/minigames/bilge_flood-01.wav",          -12.0,  0.12,  70, 10000),
        (PROMO_SFX / "enchant_shimmer.wav",           -11.2, -0.10, 220, 15000),
        ("sfx/events/event_electric_zap-01.wav",      -10.8,  0.00, 180, 14500),
    ]
    for wf, (sp, gdb, pan, hpf, lpf) in zip(IB_WAVE_FRAMES, ib_wave_cues):
        tw = T_PORTAL_IB_END + wf / 60.0
        cue(tw - 0.015, PROMO_SFX / "enchant_whoosh.wav", -14.5, pan * 0.6, 140, 13000, 0.48, 0.004, 0.14)
        cue(tw + 0.012, sp, gdb, pan, hpf, lpf, 0.65, 0.002, 0.15)

    # 6-blade SLR shutter crisp snap -> Realism ocean
    cue(T_IB_6WORLDS_END + 0.12, "sfx/events/event_scissors_snip-01.wav", -6.2, 0.0, 240, 15000, 0.38, 0.001, 0.05)
    cue(T_IB_SHUTTER_END - 0.012, "sfx/cave_god/toss_impact.mp3", -9.0, 0.0, 28, 4200, 1.85, 0.001, 0.35)
    cue(T_IB_SHUTTER_END + 0.04, "sfx/minigames/bilge_flood-01.wav", -14.2, 0.0, 50, 5800, 2.20, 0.15, 0.55)

    # Portal #6 -> Boss II
    cue(T_IB_REALISM_END + 0.18, PROMO_SFX / "map_open.wav", -10.2, 0.0, 130, 13000, 0.70, 0.003, 0.12)
    cue(T_IB_REALISM_END + 0.72, PROMO_SFX / "map_select.wav", -7.0, -0.18, 120, 14000, 0.85, 0.002, 0.12)
    cue(T_PORTAL_SM_END - 0.30, PROMO_SFX / "wipe_map.wav", -8.8, 0.0, 100, 13000, 0.55, 0.005, 0.10)

    cue(T_PORTAL_SM_END - 0.01, "sfx/minigames/cauldron_gong-01.wav", -10.0, 0.0, 60, 12500, 2.40, 0.002, 0.35)
    cue(T_PORTAL_SM_END + 0.40, "sfx/minigames/bilge_flood-01.wav", -13.2, 0.0, 55, 7800, 2.80, 0.35, 0.65)
    cue(T_PORTAL_SM_END + 0.55, PROMO_SFX / "enchant_shimmer.wav", -12.4, 0.0, 320, 15000, 2.40, 0.18, 0.55)
    cue(T_PORTAL_SM_END + 3.25, PROMO_SFX / "bell_bowl.wav", -12.4, 0.0, 160, 12500, 2.40, 0.02, 0.65)

    cue(T_SM_MOON_END - 0.02, PROMO_SFX / "enchant_whoosh.wav", -11.4, 0.0, 110, 12500, 1.10, 0.02, 0.25)
    cue(t_sun_burst, "sfx/minigames/cauldron_gong-01.wav", -9.8, 0.0, 55, 12800, 2.50, 0.004, 0.45)
    cue(t_sun_burst + 0.02, "sfx/cave_god/toss_impact.mp3", -11.4, 0.0, 30, 4600, 1.60, 0.003, 0.35)

    cue(T_SM_SUN_END + 0.02, "sfx/the_legacy/HeartBeat_1.ogg", -11.0, 0.0, 28, 1600, 1.10, 0.01, 0.20)
    cue(T_SM_SUN_END + 4.20, "sfx/the_legacy/HeartBeat_1.ogg", -10.4, 0.0, 28, 1800, 0.95, 0.01, 0.15)
    cue(T_SM_DR_PEAK - 0.62, PROMO_SFX / "bell_tingsha.wav", -10.2, 0.0, 520, 15000, 1.10, 0.005, 0.28)
    cue(T_SM_DR_PEAK - 0.015, "sfx/minigames/cauldron_gong-01.wav", -7.8, 0.0, 48, 13800, None, 0.002, 0.45)
    cue(T_SM_DR_PEAK - 0.018, "sfx/cave_god/toss_impact.mp3", -8.6, 0.0, 26, 4800, 2.20, 0.001, 0.40)
    cue(T_SM_DR_PEAK + 0.010, PROMO_SFX / "enchant_shimmer.wav", -10.2, 0.0, 260, 15000, 2.40, 0.004, 0.50)

    cue(T_SM_FUSION_END - 0.010, PROMO_SFX / "regent_slash.wav", -8.6, 0.0, 200, 15000, 0.72, 0.001, 0.14)
    cue(T_SM_FUSION_END - 0.012, PROMO_SFX / "cavegod_slam.wav", -9.0, 0.0, 38, 11000, 0.95, 0.001, 0.20)

    # Cliff drop-out -> Live Settings Page 2-layer vanilla UI clicks
    cue(T_SPLIT_END - 0.012, "sfx/minigames/cauldron_gong-01.wav", -8.6, 0.0, 52, 13000, 2.80, 0.002, 0.45)
    cue(T_SPLIT_END - 0.018, "sfx/cave_god/toss_impact.mp3", -9.8, 0.0, 28, 4600, 1.85, 0.002, 0.40)
    ts_cfg = T_SPLIT_END
    cue(ts_cfg + 0.14, PROMO_SFX / "deck_open.wav", -11.4, 0.0, 180, 14000, 0.55, 0.004, 0.12)
    put_ui_click_2layer(ts_cfg + 42.0 / 60.0, -12.0, pan=0.12)
    put_ui_click_2layer(ts_cfg + 76.0 / 60.0, -11.8, pan=0.12)
    cue(ts_cfg + 120.0 / 60.0, PROMO_SFX / "map_select.wav", -9.8, 0.0, 180, 14000, 0.45, 0.002, 0.10)
    cue(ts_cfg + 156.0 / 60.0, PROMO_SFX / "relic_activate.wav", -10.8, 0.0, 220, 14500, 0.55, 0.002, 0.12)
    for tk in (166, 178, 190, 204, 216):
        cue(ts_cfg + tk / 60.0, PROMO_SFX / "ui_hover.wav", -12.6, -0.08 if tk % 2 == 0 else 0.08, 320, 15000, 0.16, 0.001, 0.04)
    put_ui_click_2layer(ts_cfg + 222.0 / 60.0, -11.6, pan=0.0)
    cue(ts_cfg + 250.0 / 60.0, PROMO_SFX / "map_select.wav", -9.8, 0.0, 180, 14000, 0.45, 0.002, 0.10)
    put_ui_click_2layer(ts_cfg + 308.0 / 60.0, -12.4, pan=-0.10)

    # Grand Finale End Card (`boss_defeat_stinger` sparkles)
    cue(T_SETTINGS_END + 0.06, PROMO_SFX / "logo_echo.wav", -11.8, 0.0, 90, 13500, 2.80, 0.006, 0.45)
    cue(T_END_STINGER - 0.01, PROMO_SFX / "enchant_shimmer.wav", -11.4, 0.0, 220, 15000, 2.30, 0.005, 0.45)
    cue(T_END_STINGER + 0.02, PROMO_SFX / "bell_tingsha.wav", -12.2, 0.0, 480, 15000, 2.10, 0.005, 0.45)

    # =========================================================================
    # SIDECHAIN DUCKING (`promo_v2` exponential curve, 92ms release) & SUMMING
    # =========================================================================
    duck_env = np.ones(FULL_TOTAL_SAMPLES, dtype=np.float64)
    curve = np.exp(-np.arange(int(round(0.34 * SR)), dtype=np.float64) / (0.092 * SR))
    for dt_s, depth in ducks:
        i0 = int(round(dt_s * SR))
        if 0 <= i0 < FULL_TOTAL_SAMPLES:
            cnt = min(len(curve), FULL_TOTAL_SAMPLES - i0)
            duck_env[i0 : i0 + cnt] *= 1.0 - float(depth) * curve[:cnt]
    duck_env = np.clip(duck_env, 0.45, 1.0)

    raw_mix = music_bus * duck_env[:, None] + drum_bus * 0.80 + sfx_bus * 0.88
    # Clean sub-rumble filter & generous headroom prior to two-pass linear loudnorm
    raw_mix = hp_f64(raw_mix, 24.0, order=2) * db_to_lin(-1.8)
    tail_s = int(round(1.25 * SR))
    raw_mix[-tail_s:] *= cosine_fade_out(tail_s, 1.6)[:, None]
    raw_mix[-192:] = 0.0

    assert not np.isnan(raw_mix).any() and not np.isinf(raw_mix).any(), "NaN/Inf in raw_mix!"
    peak_raw = float(np.max(np.abs(raw_mix)))
    if peak_raw > 0.84:
        trim = 0.82 / peak_raw
        raw_mix *= trim
        print(f"Bus headroom trim applied: {20*math.log10(trim):.2f} dB")

    peak_db = 20.0 * math.log10(float(np.max(np.abs(raw_mix))) + 1e-12)
    rms_db_all = rms_db_f64(raw_mix)
    lr_corr = float(np.corrcoef(raw_mix[:, 0], raw_mix[:, 1])[0, 1])
    print(f"Raw bus: peak={peak_db:.2f} dBFS | rms={rms_db_all:.2f} dBFS | L/R corr={lr_corr:+.3f}")

    # Gentle soft-knee safety limiter solely for ultra-brief (<5ms) transient spikes so linear loudnorm hits -15.4 LUFS cleanly!
    pk_a = np.abs(raw_mix)
    knee = 0.50
    hot = pk_a > knee
    if np.any(hot):
        raw_mix[hot] = np.sign(raw_mix[hot]) * (knee + 0.16 * np.tanh((pk_a[hot] - knee) / 0.16))
        print(f"Soft-knee transient tamed: {int(hot.sum())} samples ({hot.mean()*100:.3f}%) -> peak={20*math.log10(float(np.abs(raw_mix).max())):.2f} dBFS")

    raw_wav = out_dir / "v3_trailer_v4_bgm_audio_raw_f32.wav"
    master_wav = out_dir / "v3_trailer_v4_bgm_audio_master.wav"
    write_wav_f32(raw_wav, raw_mix)
    ln = run_linear_loudnorm(raw_wav, master_wav, start_i=-15.4, target_tp=-1.0, target_lra=11.5)

    # Measure per-section RMS on final mastered WAV + mono fold check
    m_arr = decode_audio_f64(master_wav)
    sections = [
        ("Intro (menu_intro_1)",       0.0, T_TITLE_END),
        ("Map Scroll (KC P1)",         T_TITLE_END, T_PORTAL_MON_END),
        ("16 Normals (KC P1)",         T_PORTAL_MON_END, T_NORMALS_END),
        ("6 Elites (KC P2 P28)",       T_PORTAL_ELI_END, T_ELITES_END),
        ("Rest Sites (LPF + Corridor)",T_PORTAL_RST_END, T_REST_END),
        ("43 Events (KC P2 P40)",      T_PORTAL_EVT_END, T_EVENTS_END),
        ("38 Potions (KC P2 P36)",     T_EVENTS_END, T_POTIONS_END),
        ("Boss I Portal (Starry LPF)", T_POTIONS_END, T_PORTAL_IB_END),
        ("Boss I Starry Corrupt",      T_PORTAL_IB_END, T_IB_STARRY_END),
        ("Boss I 6-Wave Morph",        T_IB_STARRY_END, T_IB_6WORLDS_END),
        ("Boss I Shutter Breath",      T_IB_6WORLDS_END, T_IB_SHUTTER_END),
        ("Boss I 35mm Realism",        T_IB_SHUTTER_END, T_IB_REALISM_END),
        ("Boss II Moon Rise",          T_PORTAL_SM_END, T_SM_MOON_END),
        ("Boss II Dawn -> Sun",        T_SM_MOON_END, T_SM_SUN_END),
        ("Boss II Syzygy Build",       T_SM_SUN_END, T_SM_DR_PEAK),
        ("Boss II Diamond Ring Peak",  T_SM_DR_PEAK, T_SPLIT_END),
        ("Settings Page (Corridor)",   T_SPLIT_END, T_SETTINGS_END),
        ("End Card (Defeat Stinger)",  T_SETTINGS_END, FULL_DURATION_SEC),
    ]
    sec_stats = []
    print("\n=== Section Balance (Mastered WAV) ===")
    for label, a, b in sections:
        seg = m_arr[int(round(a * SR)) : int(round(b * SR))]
        rdb = rms_db_f64(seg)
        pdb = 20.0 * math.log10(float(np.max(np.abs(seg))) + 1e-12)
        corr = float(np.corrcoef(seg[:, 0], seg[:, 1])[0, 1]) if len(seg) > 10 else 1.0
        sec_stats.append({"label": label, "t0": round(a, 3), "t1": round(b, 3), "rms_db": round(rdb, 2), "peak_db": round(pdb, 2), "lr_corr": round(corr, 3)})
        print(f"  {a:6.2f}->{b:6.2f}s | {label:28s} | RMS {rdb:6.2f} dB | PK {pdb:6.2f} dB | corr {corr:+.2f}")

    # Boundary discontinuity click check across all hard splice instants
    seam_times = [T_TITLE_END, T_PORTAL_MON_END, T_NORMALS_END, T_PORTAL_ELI_END, T_ELITES_END,
                  T_PORTAL_EVT_END, T_EVENTS_END, T_POTIONS_END, T_PORTAL_IB_END,
                  *(T_PORTAL_IB_END + wf / 60.0 for wf in IB_WAVE_FRAMES),
                  T_IB_SHUTTER_END, T_IB_REALISM_END, T_PORTAL_SM_END, T_SM_MOON_END,
                  t_rise_start, t_sun_burst, T_SM_SUN_END, T_SM_DR_PEAK, T_SPLIT_END, T_SETTINGS_END]
    max_step = 0.0
    for st in seam_times:
        ci = int(round(st * SR))
        win = m_arr[max(1, ci - 240) : min(len(m_arr), ci + 240)]
        step = float(np.max(np.abs(np.diff(win, axis=0))))
        max_step = max(max_step, step)
    print(f"\nMax adjacent-sample jump across {len(seam_times)} transition windows: {max_step:.4f}")

    ebu_wav = measure_ebur128(master_wav)
    print("\nEBUR128 mastered WAV:\n" + ebu_wav)

    # Remux with BIT-EXACT video copy (`-c:v copy`, original v3 MP4 completely untouched!)
    src_mp4 = out_dir / "sts2_things_v3_0_0_trailer_final_1080p60.mp4"
    dst_mp4 = out_dir / "sts2_things_v3_0_0_trailer_final_v4_bgm_1080p60.mp4"
    mp4_info = {}
    if not args.skip_remux:
        assert src_mp4.is_file(), f"Missing source trailer video: {src_mp4}"
        print(f"\nRemuxing lossless video copy -> {dst_mp4.name} ...")
        subprocess.run([
            "ffmpeg", "-y", "-v", "error",
            "-i", str(src_mp4),
            "-i", str(master_wav),
            "-map", "0:v:0", "-map", "1:a:0",
            "-c:v", "copy",
            "-c:a", "aac", "-b:a", "320k", "-ar", str(SR), "-ac", "2",
            "-movflags", "+faststart",
            "-shortest",
            str(dst_mp4),
        ], check=True)
        pr = subprocess.run([
            "ffprobe", "-v", "error",
            "-show_entries", "format=duration,size,bit_rate",
            "-show_entries", "stream=codec_type,codec_name,duration,nb_frames,bit_rate,sample_rate,channels",
            "-of", "json", str(dst_mp4),
        ], capture_output=True, text=True, check=True)
        pd = json.loads(pr.stdout)
        vdur = float(pd["streams"][0]["duration"])
        adur = float(pd["streams"][1]["duration"])
        ebu_mp4 = measure_ebur128(dst_mp4)
        mp4_info = {
            "file": str(dst_mp4),
            "bytes": dst_mp4.stat().st_size,
            "mib": round(dst_mp4.stat().st_size / 1048576.0, 2),
            "sha256": sha256_file(dst_mp4),
            "video_duration": vdur,
            "audio_duration": adur,
            "av_drift_sec": round(abs(vdur - adur), 6),
            "nb_video_frames": pd["streams"][0].get("nb_frames"),
            "ebur128_mp4": ebu_mp4,
        }
        print(f"REMUX OK: {dst_mp4.name} ({mp4_info['mib']} MiB, drift={mp4_info['av_drift_sec']:.6f}s, sha256={mp4_info['sha256'][:12].upper()})")
        print("EBUR128 decoded MP4 AAC:\n" + ebu_mp4)

    # Diagnostic acoustic plot
    old_wav = out_dir / "v3_trailer_full_audio_master.wav"
    plot_png = out_dir / "v4_bgm_acoustic_audit.png"
    build_audit_plot(master_wav, old_wav if old_wav.is_file() else None, plot_png, sec_stats)
    print(f"Saved acoustic audit plot: {plot_png}")

    # Export 4 focused MP3 audition slices to scratch for real listening QA!
    aud_dir = cache_dir / "v4_bgm_audition"
    aud_dir.mkdir(parents=True, exist_ok=True)
    for tag, ss, dur in [
        ("01_intro_map_normals", 0.0, 20.0),
        ("02_elites_rest_events", 23.0, 26.0),
        ("03_potions_boss1_8worlds", 55.0, 22.0),
        ("04_boss2_eclipse_cfg_end", 76.0, 40.0),
    ]:
        subprocess.run([
            "ffmpeg", "-y", "-v", "error", "-ss", f"{ss:.2f}", "-t", f"{dur:.2f}",
            "-i", str(master_wav), "-c:a", "libmp3lame", "-b:a", "192k",
            str(aud_dir / f"{tag}.mp3"),
        ], check=True)

    # Remove huge raw float32 intermediate after mastering unless debugging
    report = {
        "duration_sec": FULL_DURATION_SEC,
        "sample_rate": SR,
        "kc_stretch_ratio": round(KC_RATIO, 6),
        "ib_anchor_bar": IB_ANCHOR_BAR,
        "ib_loop_t0_sec": round(ib_loop_t0, 4),
        "max_seam_sample_step": round(max_step, 5),
        "loudnorm": ln,
        "ebur128_wav": ebu_wav,
        "master_wav_sha256": sha256_file(master_wav),
        "sections": sec_stats,
        "mp4": mp4_info,
    }
    rep_path = out_dir / "v4_bgm_audio_report.json"
    rep_path.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
    if raw_wav.is_file() and not args.keep_audition:
        raw_wav.unlink()
    print(f"DONE! Report: {rep_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
