#!/usr/bin/env python3
"""Prepare adaptive multi-phase Boss BGM WAV stems & Godot .import files for
Act 3 "Journey" Boss: 杰作 #A0002 日 · #A0003 月 / 未竟之作 #A???? 曀
(ThingsSunAndMoonBossEncounter).

Master source:
    source_assets/music/sun_and_moon/sun_and_moon_boss_master.wav
    (derived from D:\\Download\\The March of the Void.wav — 48 kHz stereo PCM16, 141.60s, ~97.6 BPM)

Vanilla FMOD .bank-aligned adaptive stems under music/sun_and_moon/:
    1. sun_and_moon_boss_theme.wav      Intro (8b) + Phase 1 Moon loop (16b), Forward loop_begin at Moon start
    2. sun_and_moon_dawn_hold.wav       Dawn Rest intermission hold (4b, warm LPF ~780 Hz, -27.8 dBFS loop)
    3. sun_and_moon_sunrise_transit.wav Sunrise anticipation sweep (1b rising swell + 0.25s overhang, one-shot)
    4. sun_and_moon_sun_loop.wav        Phase 2 Sun loop (16b blazing brass & pipe organ march)
    5. sun_and_moon_syzygy_hold.wav     Syzygy convergence hold (4b towering suspended organ chords loop)
    6. sun_and_moon_eclipse_loop.wav    Phase 3 Eclipse climax loop (12b: C2 natural release + C1 assault)
    7. sun_and_moon_defeat_stinger.wav  Victory / defeat stinger (final bar + cadence hit + natural hall decay)

Usage:
    python tools/BossMusic/prepare_sun_and_moon_music.py
    python tools/BossMusic/prepare_sun_and_moon_music.py --render-audition <scratch_dir> --render-chart
"""
from __future__ import annotations

import argparse
import hashlib
import shutil
import subprocess
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
SAMPLE_RATE = 48_000
QOA_SLICE_SAMPLES = 20

MASTER_PATH = ROOT / "source_assets" / "music" / "sun_and_moon" / "sun_and_moon_boss_master.wav"
FALLBACK_DOWNLOAD = Path(r"D:\Download\The March of the Void.wav")
OUT_DIR = ROOT / "music" / "sun_and_moon"
CHART_PATH = ROOT / "docs" / "previews" / "sun-and-moon-boss-music-architecture.png"

# Combat body reference target (single global gain preserves natural phase dynamic ramp!)
# Combat body = Moon A (20.205..60.105) + Sun B (60.105..99.495) + Eclipse C1/C2 (99.495..119.180, 128.940..138.755)
COMBAT_BODY_TARGET_RMS_DB = -19.0
DAWN_HOLD_TARGET_RMS_DB = -27.5
PEAK_LIMIT_DB = -2.0

# Exact bar-locked macro timestamps (seconds) verified by 2.67ms STFT onset flux & ear audition:
T_START = 0.175          # Trim 175ms digital silence before first horn/drone onset (~0.20s)
T_INTRO_MID = 10.205     # Bar 5 (4 bars in)
T_SUNRISE_1B = 17.710    # Bar 8 (1 bar before Moon downbeat — rising orchestral sweep!)
T_SUNRISE_2B = 15.220    # Bar 7 (2 bars before Moon downbeat, optional reference)
T_MOON_START = 20.205    # Bar 9 — Section A1 downbeat (Moon P1 entry)
T_MOON_END = 60.105      # Bar 25 — 16 bars (39.90s), Section B1 downbeat (Sun P2 entry)
T_SUN_START = 60.105     # Bar 25 — Section B1 blazing brass & pipe organ fanfare
T_SUN_END = 99.495       # Bar 41 — 16 bars (39.39s), Section C1 downbeat
T_ECL_C1_START = 99.495  # Bar 41 — Section C1 fierce full-orchestra assault
T_ECL_C1_END = 119.180   # Bar 49 — 8 bars (19.685s), quiet dip before Syzygy suspended chord
T_SYZYGY_START = 119.180 # Bar 49 — Towering suspended cathedral organ/brass chords
T_SYZYGY_END = 128.940   # Bar 53 — 4 bars (9.76s), thunderous C2 downbeat resolution
T_ECL_C2_START = 128.940 # Bar 53 — Final furious climax march (natural continuation of Syzygy!)
T_ECL_C2_END = 138.755   # Bar 57 — 4 bars (9.815s), final cadence hit
T_STINGER_START = 136.310 # Bar 56 — Final 1-bar buildup into 138.77s cadence hit
T_STINGER_END = 141.580   # End of natural cathedral reverb tail


def ensure_master() -> None:
    MASTER_PATH.parent.mkdir(parents=True, exist_ok=True)
    if not MASTER_PATH.is_file() and FALLBACK_DOWNLOAD.is_file():
        shutil.copy2(FALLBACK_DOWNLOAD, MASTER_PATH)
    if not MASTER_PATH.is_file():
        raise FileNotFoundError(f"Sun & Moon Boss BGM master WAV not found: {MASTER_PATH}")


def load_pcm(path: Path) -> np.ndarray:
    with wave.open(str(path), "rb") as w:
        ch, sw, sr, nf = w.getnchannels(), w.getsampwidth(), w.getframerate(), w.getnframes()
        if ch != 2 or sw != 2 or sr != SAMPLE_RATE:
            raise RuntimeError(f"Expected 48kHz stereo PCM16 WAV for {path}, got ch={ch}, sw={sw}, sr={sr}")
        raw = np.frombuffer(w.readframes(nf), dtype="<i2").reshape(-1, 2)
    return raw.astype(np.float64) / 32768.0


def biquad_shelf(sr: int, freq: float, gain_db: float, slope: float = 0.70, kind: str = "low") -> np.ndarray:
    amp = 10.0 ** (gain_db / 40.0)
    w0 = 2.0 * np.pi * freq / sr
    cw, sw = np.cos(w0), np.sin(w0)
    alpha = sw / 2.0 * np.sqrt((amp + 1.0 / amp) * (1.0 / slope - 1.0) + 2.0)
    sq = 2.0 * np.sqrt(amp) * alpha
    if kind == "low":
        b0 = amp * ((amp + 1.0) - (amp - 1.0) * cw + sq)
        b1 = 2.0 * amp * ((amp - 1.0) - (amp + 1.0) * cw)
        b2 = amp * ((amp + 1.0) - (amp - 1.0) * cw - sq)
        a0 = (amp + 1.0) + (amp - 1.0) * cw + sq
        a1 = -2.0 * ((amp - 1.0) + (amp + 1.0) * cw)
        a2 = (amp + 1.0) + (amp - 1.0) * cw - sq
    else:
        b0 = amp * ((amp + 1.0) + (amp - 1.0) * cw + sq)
        b1 = -2.0 * amp * ((amp - 1.0) + (amp + 1.0) * cw)
        b2 = amp * ((amp + 1.0) + (amp - 1.0) * cw - sq)
        a0 = (amp + 1.0) - (amp - 1.0) * cw + sq
        a1 = 2.0 * ((amp - 1.0) - (amp + 1.0) * cw)
        a2 = (amp + 1.0) - (amp - 1.0) * cw - sq
    return np.array([[b0 / a0, b1 / a0, b2 / a0, 1.0, a1 / a0, a2 / a0]], dtype=np.float64)


def sos_zero_phase_mag_sq(freqs: np.ndarray, sr: int, sos: np.ndarray) -> np.ndarray:
    """Exact squared magnitude |H(e^{j*w})|^2 of cascaded biquad sections (matches sosfiltfilt)."""
    w = 2.0 * np.pi * freqs / sr
    z1 = np.exp(-1j * w)
    z2 = z1 * z1
    mag_sq = np.ones_like(freqs, dtype=np.float64)
    for b0, b1, b2, a0, a1, a2 in sos:
        num = b0 + b1 * z1 + b2 * z2
        den = a0 + a1 * z1 + a2 * z2
        mag_sq *= (num.real ** 2 + num.imag ** 2) / np.maximum(den.real ** 2 + den.imag ** 2, 1e-24)
    return mag_sq


def butter2_zero_phase_mag_sq(freqs: np.ndarray, cutoff_hz: float, kind: str) -> np.ndarray:
    """Exact squared magnitude |H(e^{j*w})|^2 of a bilinear 2nd-order Butterworth filter applied twice."""
    wc = np.tan(np.pi * cutoff_hz / SAMPLE_RATE)
    # Clamp slightly below Nyquist to avoid tan(pi/2) inf -> NaN
    wf = np.tan(np.minimum(freqs / SAMPLE_RATE, 0.499999) * np.pi)
    if kind == "low":
        h = 1.0 / (1.0 + (wf / max(wc, 1e-12)) ** 4)
        h[freqs >= SAMPLE_RATE * 0.5] = 0.0
        return h
    h = 1.0 / (1.0 + (wc / np.maximum(wf, 1e-12)) ** 4)
    h[freqs <= 0.0] = 0.0
    return h


def fft_zero_phase_filter(sig: np.ndarray, response_fn, pad_samples: int = 8192) -> np.ndarray:
    """Pure-NumPy zero-phase spectral filter with reflection padding (no SciPy required)."""
    n = len(sig)
    pad = min(pad_samples, max(0, n - 1))
    if pad > 0:
        padded = np.pad(sig, ((pad, pad), (0, 0)), mode="reflect")
    else:
        padded = sig
    nfft = 1 << int(np.ceil(np.log2(max(16, len(padded)))))
    freqs = np.fft.rfftfreq(nfft, 1.0 / SAMPLE_RATE)
    gain = response_fn(freqs)[:, None]
    spec = np.fft.rfft(padded, n=nfft, axis=0)
    out = np.fft.irfft(spec * gain, n=nfft, axis=0)
    return out[pad : pad + n]


def apply_vanilla_master_eq(pcm: np.ndarray) -> np.ndarray:
    """Gentle zero-phase acoustic mastering aligned with vanilla STS2 (Clark Aboud) baseline:
    - DC / sub-rumble cleanup 2nd-order HPF at 24 Hz (zero-phase -> 4th-order)
    - Warm low-shelf +2.0 dB below 155 Hz (+1.0 dB per pass)
    - Smooth high-shelf -3.2 dB above 4.8 kHz (-1.6 dB per pass)
    - Soft 2nd-order LPF at 13.0 kHz rolling off digital AI air (8-20 kHz -> ~0.01%)
    """
    sig = pcm - np.mean(pcm, axis=0, keepdims=True)
    sos_ls = biquad_shelf(SAMPLE_RATE, 155.0, +1.0, slope=0.70, kind="low")
    sos_hs = biquad_shelf(SAMPLE_RATE, 4800.0, -1.6, slope=0.70, kind="high")
    sos_shelves = np.vstack([sos_ls, sos_hs])

    def master_resp(freqs: np.ndarray) -> np.ndarray:
        return (
            butter2_zero_phase_mag_sq(freqs, 24.0, "high")
            * sos_zero_phase_mag_sq(freqs, SAMPLE_RATE, sos_shelves)
            * butter2_zero_phase_mag_sq(freqs, 13000.0, "low")
        )

    out = fft_zero_phase_filter(sig, master_resp, pad_samples=16384)

    # Single global gain based on mean combat body RMS so natural phase escalation stays intact!
    body_slices = [
        out[sec_to_idx(T_MOON_START) : sec_to_idx(T_MOON_END)],
        out[sec_to_idx(T_SUN_START) : sec_to_idx(T_SUN_END)],
        out[sec_to_idx(T_ECL_C1_START) : sec_to_idx(T_ECL_C1_END)],
        out[sec_to_idx(T_ECL_C2_START) : sec_to_idx(T_ECL_C2_END)],
    ]
    body_sq = np.mean([float(np.mean(s ** 2)) for s in body_slices])
    body_rms = np.sqrt(max(body_sq, 1e-18))
    gain = (10.0 ** (COMBAT_BODY_TARGET_RMS_DB / 20.0)) / body_rms
    out *= gain
    return soft_limit(out)


def soft_limit(sig: np.ndarray, ceiling_db: float = PEAK_LIMIT_DB) -> np.ndarray:
    out = sig.copy()
    ceiling = 10.0 ** (ceiling_db / 20.0)
    peak = float(np.max(np.abs(out)))
    if peak > ceiling:
        thresh = ceiling * 0.85
        mag = np.abs(out)
        over = mag > thresh
        out[over] = np.sign(out[over]) * (
            thresh + (ceiling - thresh) * np.tanh((mag[over] - thresh) / (ceiling - thresh))
        )
    return out


def sec_to_idx(sec: float) -> int:
    return int(round(sec * SAMPLE_RATE))


def align_qoa(idx: int) -> int:
    return int(round(idx / QOA_SLICE_SAMPLES)) * QOA_SLICE_SAMPLES


def best_phase_shift(ref: np.ndarray, cand_src: np.ndarray, center: int, win: int, max_shift: int) -> int:
    """Find small sample offset within [-max_shift, +max_shift] maximizing stereo waveform correlation."""
    r = ref.mean(axis=1)
    r_norm = float(np.linalg.norm(r))
    if r_norm < 1e-9:
        return center
    best_c = -1e18
    best_i = center
    lo = max(0, center - max_shift)
    hi = min(len(cand_src) - win, center + max_shift)
    # Vectorized coarse-to-fine search
    for off in range(lo, hi + 1, 2):
        seg = cand_src[off : off + win].mean(axis=1)
        denom = r_norm * (float(np.linalg.norm(seg)) + 1e-12)
        score = float(np.dot(r, seg)) / denom
        if score > best_c:
            best_c = score
            best_i = off
    for off in range(max(lo, best_i - 2), min(hi, best_i + 2) + 1):
        seg = cand_src[off : off + win].mean(axis=1)
        denom = r_norm * (float(np.linalg.norm(seg)) + 1e-12)
        score = float(np.dot(r, seg)) / denom
        if score > best_c:
            best_c = score
            best_i = off
    return best_i


def eq_power_xfade(a_out: np.ndarray, b_in: np.ndarray) -> np.ndarray:
    """Equal-power sin/cos crossfade over matching length arrays."""
    n = len(a_out)
    t = np.linspace(0.0, 0.5 * np.pi, n, endpoint=False, dtype=np.float64)[:, None]
    return a_out * np.cos(t) + b_in * np.sin(t)


def build_pre_end_loop(
    master: np.ndarray,
    start_idx: int,
    end_idx: int,
    xfade_sec: float = 0.085,
    search_ms: float = 12.0,
) -> tuple[np.ndarray, int]:
    """Slice [start_idx : end_idx] and blend the tail [end-xf : end] with the pre-start lead-in
    [start-xf : start], so frame `start_idx` (the downbeat attack!) remains 100% crisp and unblurred
    while wrapping seamlessly from the end back into `start_idx`."""
    xf = sec_to_idx(xfade_sec)
    max_shift = sec_to_idx(search_ms / 1000.0)
    pre_ref = master[start_idx - xf : start_idx]
    aligned_end_pre = best_phase_shift(pre_ref, master, end_idx - xf, xf, max_shift)
    final_end = aligned_end_pre + xf
    seg = master[start_idx:final_end].copy()
    seg[-xf:] = eq_power_xfade(seg[-xf:], pre_ref)
    return seg, final_end


def build_tail_fold_loop(
    master: np.ndarray,
    start_idx: int,
    end_idx: int,
    fold_sec: float = 0.65,
    pre_xfade_sec: float = 0.045,
) -> np.ndarray:
    """Slice [start_idx : end_idx], fold decaying tail [end : end+fold] gently onto start,
    and apply a crisp pre-end crossfade for phase-continuous loop wrap."""
    xf = sec_to_idx(pre_xfade_sec)
    seg = master[start_idx:end_idx].copy()
    nf = min(sec_to_idx(fold_sec), len(master) - end_idx, len(seg) // 4)
    if nf > 0:
        tail = master[end_idx : end_idx + nf].copy()
        w = (0.5 + 0.5 * np.cos(np.linspace(0.0, np.pi, nf, endpoint=False)))[:, None]
        seg[:nf] += tail * (w * 0.55)
    if start_idx >= xf:
        pre = master[start_idx - xf : start_idx]
        seg[-xf:] = eq_power_xfade(seg[-xf:], pre)
    return seg


def build_intro_plus_moon(master: np.ndarray) -> tuple[np.ndarray, int]:
    """Build sun_and_moon_boss_theme.wav:
    - Intro [T_START .. T_MOON_START] completely unedited
    - Phase 1 Moon [T_MOON_START .. T_MOON_END] with crisp pre-end equal-power blend back to T_MOON_START
    - loop_begin aligned to QOA_SLICE_SAMPLES (20 frames = 0.42ms) so Godot Forward loop is exact
      and first-pass Intro -> Moon transition has ZERO splice!
    """
    s_start = sec_to_idx(T_START)
    s_moon = sec_to_idx(T_MOON_START)
    # Shift s_start slightly (<=10 samples = 0.2ms) so (s_moon - s_start) is an exact multiple of 20
    intro_len = align_qoa(s_moon - s_start)
    s_start = s_moon - intro_len

    intro = master[s_start:s_moon].copy()
    r0 = sec_to_idx(0.012)
    intro[:r0] *= (0.5 - 0.5 * np.cos(np.linspace(0.0, np.pi, r0)))[:, None]

    moon, _ = build_pre_end_loop(master, s_moon, sec_to_idx(T_MOON_END), xfade_sec=0.095, search_ms=14.0)
    combined = np.vstack([intro, moon])
    return soft_limit(combined), intro_len


def build_dawn_hold(master: np.ndarray) -> np.ndarray:
    """Build serene muffled pre-dawn celestial drone loop (mirrors vanilla Test Subject Hold_A).
    Derived from the quiet opening horn/strings pad [0.28..9.88s] (stopping cleanly before the
    10.21s intro percussion accent), warm LPF ~760 Hz, soft-limited for glass-smooth rest ambiance."""
    s0 = sec_to_idx(0.280)
    s1 = sec_to_idx(9.880)
    # Give extra padding before filtering to avoid edge transients
    pad = sec_to_idx(1.0)
    raw = master[max(0, s0 - pad) : min(len(master), s1 + pad)].copy()

    def dawn_resp(freqs: np.ndarray) -> np.ndarray:
        return (
            butter2_zero_phase_mag_sq(freqs, 42.0, "high")
            * butter2_zero_phase_mag_sq(freqs, 760.0, "low")
        )

    filtered = fft_zero_phase_filter(raw, dawn_resp, pad_samples=8192)

    off0 = s0 - max(0, s0 - pad)
    length = s1 - s0
    core = filtered[off0 : off0 + length].copy()

    # Smooth 1.35s internal crossfade loop (trim end by xf and equal-power wrap onto start)
    xf = sec_to_idx(1.35)
    body = core[:-xf].copy()
    tail = core[-xf:].copy()
    body[:xf] = eq_power_xfade(tail, body[:xf])

    body -= np.mean(body, axis=0, keepdims=True)
    cur_rms = float(np.sqrt(np.mean(body ** 2)))
    body *= (10.0 ** (DAWN_HOLD_TARGET_RMS_DB / 20.0)) / max(cur_rms, 1e-12)
    # Gentle soft-knee limiting tames the low timpani swell at ~5s for serene rest-turn balance
    body = soft_limit(body, ceiling_db=-16.0)
    cur_rms2 = float(np.sqrt(np.mean(body ** 2)))
    body *= (10.0 ** (DAWN_HOLD_TARGET_RMS_DB / 20.0)) / max(cur_rms2, 1e-12)
    return soft_limit(body, ceiling_db=-15.5)


def build_sunrise_transit(master: np.ndarray) -> np.ndarray:
    """1-bar rising string/horn sweep [17.710..20.205s] (2.495s) + 0.30s faded overhang
    so Sunrise cues launch right into Phase 2 Sun downbeat at BeginSunRise(2.8f) with zero gap."""
    s0 = sec_to_idx(T_SUNRISE_1B)
    s_hit = sec_to_idx(T_MOON_START)
    overhang = sec_to_idx(0.30)
    seg = master[s0 : s_hit + overhang].copy()

    # Smooth 0.48s fade-in from Dawn Hold
    fi = sec_to_idx(0.48)
    seg[:fi] *= (0.5 - 0.5 * np.cos(np.linspace(0.0, np.pi, fi)))[:, None]
    # Smooth overhang fade-out after the 2.495s handoff point (covers frame jitter during crossfade)
    fo = overhang
    seg[-fo:] *= (0.5 + 0.5 * np.cos(np.linspace(0.0, np.pi, fo)))[:, None]
    # Gentle swell into the Sun fanfare downbeat
    swell_n = s_hit - s0
    seg[:swell_n] *= np.linspace(0.76, 1.15, swell_n)[:, None]
    return soft_limit(seg)


def build_sun_loop(master: np.ndarray) -> np.ndarray:
    """Phase 2 Sun loop: 16 bars [60.105..99.495s] (~39.39s), blazing imperial brass & pipe organ."""
    seg, _ = build_pre_end_loop(
        master,
        sec_to_idx(T_SUN_START),
        sec_to_idx(T_SUN_END),
        xfade_sec=0.095,
        search_ms=14.0,
    )
    return soft_limit(seg)


def build_syzygy_hold(master: np.ndarray) -> np.ndarray:
    """Syzygy convergence hold: 4 bars [119.180..128.940s] (~9.76s) of towering suspended cathedral
    organ/brass chords. Lush 0.42s crossfade wrap so sustained organ chords breathe smoothly if the
    player holds on the Eclipse Warning turn longer than 4 bars."""
    s0 = sec_to_idx(T_SYZYGY_START)
    s1 = sec_to_idx(T_SYZYGY_END)
    seg, _ = build_pre_end_loop(master, s0, s1, xfade_sec=0.420, search_ms=18.0)
    return soft_limit(seg)


def build_eclipse_loop(master: np.ndarray, order: str = "C2_C1") -> np.ndarray:
    """Phase 3 Eclipse climax loop (12 bars, ~29.50s).
    Default order 'C2_C1' opens on 128.940s (100% unedited original resolution straight out of syzygy_hold!),
    then drives into fierce C1 [99.495..119.180s] and loops cleanly back into C2.
    """
    xf = sec_to_idx(0.090)
    max_shift = sec_to_idx(14.0 / 1000.0)

    c1_s = sec_to_idx(T_ECL_C1_START)
    c1_e = sec_to_idx(T_ECL_C1_END)
    c2_s = sec_to_idx(T_ECL_C2_START)
    c2_e = sec_to_idx(T_ECL_C2_END)

    def join_ab(a_s: int, a_e: int, b_s: int, b_e: int) -> np.ndarray:
        # Align A's end into B's pre-start, and B's end into A's pre-start!
        pre_b = master[b_s - xf : b_s]
        a_end_pre = best_phase_shift(pre_b, master, a_e - xf, xf, max_shift)
        part_a = master[a_s : a_end_pre + xf].copy()
        part_a[-xf:] = eq_power_xfade(part_a[-xf:], pre_b)

        pre_a = master[a_s - xf : a_s]
        b_end_pre = best_phase_shift(pre_a, master, b_e - xf, xf, max_shift)
        part_b = master[b_s : b_end_pre + xf].copy()
        part_b[-xf:] = eq_power_xfade(part_b[-xf:], pre_a)
        return np.vstack([part_a, part_b])

    if order == "C2_C1":
        seg = join_ab(c2_s, c2_e, c1_s, c1_e)
    else:
        seg = join_ab(c1_s, c1_e, c2_s, c2_e)
    return soft_limit(seg)


def build_defeat_stinger(master: np.ndarray) -> np.ndarray:
    """Victory / Defeat stinger: final buildup bar [136.310..138.77s] + thunderous cadence hit
    + complete natural cathedral reverb decay [138.77..141.58s] (~5.27s)."""
    s0 = sec_to_idx(T_STINGER_START)
    s1 = min(len(master), sec_to_idx(T_STINGER_END))
    seg = master[s0:s1].copy()
    fi = sec_to_idx(0.025)
    fo = sec_to_idx(0.180)
    seg[:fi] *= (0.5 - 0.5 * np.cos(np.linspace(0.0, np.pi, fi)))[:, None]
    seg[-fo:] *= (0.5 + 0.5 * np.cos(np.linspace(0.0, np.pi, fo)))[:, None]
    return soft_limit(seg)


def measure_metrics(sig: np.ndarray) -> dict[str, float]:
    mono = sig.mean(axis=1)
    rms = 20.0 * np.log10(float(np.sqrt(np.mean(sig ** 2))) + 1e-12)
    pk = 20.0 * np.log10(float(np.max(np.abs(sig))) + 1e-12)
    nfft = min(16384, max(2048, 1 << int(np.floor(np.log2(max(2048, len(mono)))))))
    hop = nfft // 2
    win = np.hanning(nfft)
    acc = np.zeros(nfft // 2 + 1)
    cnt = 0
    for i in range(0, max(1, len(mono) - nfft + 1), hop):
        chunk = mono[i : i + nfft]
        if len(chunk) < nfft:
            chunk = np.pad(chunk, (0, nfft - len(chunk)))
        acc += np.abs(np.fft.rfft(chunk * win)) ** 2
        cnt += 1
    acc /= max(cnt, 1)
    freqs = np.fft.rfftfreq(nfft, 1.0 / SAMPLE_RATE)
    tot = float(acc.sum()) + 1e-18
    cent = float(np.sum(freqs * np.sqrt(acc)) / (np.sum(np.sqrt(acc)) + 1e-18))
    r85 = float(freqs[np.searchsorted(np.cumsum(acc) / tot, 0.85)])
    air = float(100.0 * acc[(freqs >= 8000) & (freqs < 20000)].sum() / tot)
    bass = float(100.0 * acc[(freqs >= 60) & (freqs < 150)].sum() / tot)
    return {
        "dur": len(sig) / SAMPLE_RATE,
        "frames": float(len(sig)),
        "rms": rms,
        "peak": pk,
        "crest": pk - rms,
        "cent": cent,
        "r85": r85,
        "bass_pct": bass,
        "air_pct": air,
    }


def write_wav_pcm16(path: Path, pcm_float: np.ndarray) -> np.ndarray:
    path.parent.mkdir(parents=True, exist_ok=True)
    pcm16 = np.round(np.clip(pcm_float, -1.0, 1.0) * 32767.0).astype("<i2")
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SAMPLE_RATE)
        w.writeframes(pcm16.tobytes())
    return pcm16


def write_godot_wav(
    out_path: Path,
    pcm_float: np.ndarray,
    uid_prefix: str,
    loop: bool,
    loop_begin: int = 0,
    loop_end: int = -1,
) -> list[int]:
    pcm16 = write_wav_pcm16(out_path, pcm_float)
    rel_res = "res://" + out_path.relative_to(ROOT).as_posix()
    md5_hex = hashlib.md5(rel_res.encode("utf-8")).hexdigest()
    uid_seed = hashlib.sha1(rel_res.encode("utf-8")).hexdigest()[:10]
    sample_dest = f"res://.godot/imported/{out_path.name}-{md5_hex}.sample"
    loop_mode = 2 if loop else 0
    import_text = f"""[remap]

importer="wav"
type="AudioStreamWAV"
uid="uid://{uid_prefix}{uid_seed}"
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
edit/loop_mode={loop_mode}
edit/loop_begin={loop_begin}
edit/loop_end={loop_end}
compress/mode=2
"""
    out_path.with_name(out_path.name + ".import").write_text(
        import_text, encoding="utf-8", newline="\n"
    )
    cmp_start = loop_begin if (loop and 0 <= loop_begin < len(pcm16)) else 0
    return np.abs(pcm16[cmp_start].astype(np.int32) - pcm16[-1].astype(np.int32)).tolist()


def export_mp3(pcm_float: np.ndarray, out_mp3: Path) -> None:
    tmp_wav = out_mp3.with_suffix(".tmp.wav")
    write_wav_pcm16(tmp_wav, pcm_float)
    subprocess.run(
        [
            "ffmpeg", "-y", "-loglevel", "error",
            "-i", str(tmp_wav),
            "-codec:a", "libmp3lame", "-b:a", "192k",
            str(out_mp3),
        ],
        check=True,
    )
    tmp_wav.unlink(missing_ok=True)


def make_beep(freq: float = 880.0, dur: float = 0.09, amp: float = 0.08) -> np.ndarray:
    n = sec_to_idx(dur)
    t = np.arange(n) / SAMPLE_RATE
    env = np.sin(np.pi * np.linspace(0.0, 1.0, n)) ** 2
    tone = (amp * env * np.sin(2.0 * np.pi * freq * t))[:, None]
    return np.repeat(tone, 2, axis=1)


def render_audition_reels(
    aud_dir: Path,
    stems: dict[str, np.ndarray],
    moon_loop_begin: int,
    eclipse_alt_c1_c2: np.ndarray,
) -> None:
    aud_dir.mkdir(parents=True, exist_ok=True)
    gap = np.zeros((sec_to_idx(0.45), 2), dtype=np.float64)
    sep = np.vstack([gap, make_beep(784.0), gap])

    boss = stems["sun_and_moon_boss_theme.wav"]
    moon_only = boss[moon_loop_begin:]
    dawn = stems["sun_and_moon_dawn_hold.wav"]
    sunrise = stems["sun_and_moon_sunrise_transit.wav"]
    sun = stems["sun_and_moon_sun_loop.wav"]
    syzygy = stems["sun_and_moon_syzygy_hold.wav"]
    eclipse = stems["sun_and_moon_eclipse_loop.wav"]
    stinger = stems["sun_and_moon_defeat_stinger.wav"]

    def tail_head(seg: np.ndarray, t_sec: float = 4.0, h_sec: float = 4.0) -> np.ndarray:
        return np.vstack([seg[-sec_to_idx(t_sec):], seg[:sec_to_idx(h_sec)]])

    # Reel 1: Intro->Moon handoff, Moon wrap, Moon->Dawn xfade, Dawn wrap, Dawn->Sunrise->Sun
    intro_to_moon = boss[moon_loop_begin - sec_to_idx(4.0) : moon_loop_begin + sec_to_idx(4.0)]
    moon_wrap = tail_head(moon_only, 4.0, 4.0)
    dawn_wrap = tail_head(dawn, 3.5, 3.5)

    # Simulate Sunrise transit -> Sun downbeat with 60ms equal-power handoff at 2.495s
    handoff = sec_to_idx(T_MOON_START - T_SUNRISE_1B)
    xf_sr = sec_to_idx(0.060)
    sr_to_sun = np.vstack([
        dawn[:sec_to_idx(2.0)],
        eq_power_xfade(dawn[sec_to_idx(2.0):sec_to_idx(2.4)], sunrise[:sec_to_idx(0.4)]),
        sunrise[sec_to_idx(0.4):handoff],
        eq_power_xfade(sunrise[handoff:handoff + xf_sr], sun[:xf_sr]),
        sun[xf_sr:sec_to_idx(5.0)],
    ])
    reel1 = np.vstack([intro_to_moon, sep, moon_wrap, sep, dawn_wrap, sep, sr_to_sun])
    export_mp3(reel1, aud_dir / "reel1_moon_dawn_sunrise.mp3")

    # Reel 2: Sun wrap, Syzygy wrap, Syzygy->Eclipse(C2_C1) handoff, Eclipse internal C2->C1, Eclipse wrap C1->C2, Defeat stinger
    sun_wrap = tail_head(sun, 4.0, 4.0)
    syz_wrap = tail_head(syzygy, 3.5, 3.5)
    # Syzygy -> Eclipse direct natural seam (with 25ms runtime crossfade simulation)
    xf_se = sec_to_idx(0.025)
    syz_to_ecl = np.vstack([
        syzygy[-sec_to_idx(4.0):-xf_se],
        eq_power_xfade(syzygy[-xf_se:], eclipse[:xf_se]),
        eclipse[xf_se:sec_to_idx(4.5)],
    ])
    c2_len = sec_to_idx(T_ECL_C2_END - T_ECL_C2_START)
    ecl_mid = eclipse[c2_len - sec_to_idx(3.8) : c2_len + sec_to_idx(3.8)]
    ecl_wrap = tail_head(eclipse, 4.0, 4.0)
    # Eclipse -> Defeat stinger simulation (80ms crossfade from active loop into stinger)
    xf_st = sec_to_idx(0.080)
    ecl_to_stinger = np.vstack([
        eclipse[sec_to_idx(2.0):sec_to_idx(4.5)],
        eq_power_xfade(eclipse[sec_to_idx(4.5):sec_to_idx(4.5) + xf_st], stinger[:xf_st]),
        stinger[xf_st:],
    ])
    reel2 = np.vstack([sun_wrap, sep, syz_wrap, sep, syz_to_ecl, sep, ecl_mid, sep, ecl_wrap, sep, ecl_to_stinger])
    export_mp3(reel2, aud_dir / "reel2_sun_syzygy_eclipse_stinger.mp3")

    # Reel 3: Alt Eclipse C1_C2 comparison (internal C1->C2 & wrap C2->C1)
    c1_len = sec_to_idx(T_ECL_C1_END - T_ECL_C1_START)
    alt_mid = eclipse_alt_c1_c2[c1_len - sec_to_idx(3.5) : c1_len + sec_to_idx(3.5)]
    alt_wrap = tail_head(eclipse_alt_c1_c2, 3.5, 3.5)
    export_mp3(np.vstack([alt_mid, sep, alt_wrap]), aud_dir / "reel3_eclipse_alt_c1c2.mp3")


def render_architecture_chart(
    raw_master: np.ndarray,
    eq_master: np.ndarray,
    stem_metrics: list[tuple[str, str, dict[str, float]]],
    out_path: Path,
) -> None:
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.patches import FancyBboxPatch
    from scipy.signal import stft

    plt.rcParams["font.sans-serif"] = ["Microsoft YaHei", "SimHei", "DejaVu Sans"]
    plt.rcParams["axes.unicode_minus"] = False

    bg_fig = "#0E1117"
    bg_ax = "#141923"
    fg = "#E6EDF3"
    sub_fg = "#9AA5B4"

    fig = plt.figure(figsize=(15.5, 9.8), dpi=140, facecolor=bg_fig)
    gs = fig.add_gridspec(3, 2, height_ratios=[1.25, 1.15, 0.95], width_ratios=[1.45, 1.0],
                          hspace=0.40, wspace=0.22, left=0.06, right=0.97, top=0.88, bottom=0.07)

    fig.suptitle(
        "《日 · 月 · 曀》多阶段自适应 Boss BGM 架构与母带审计  |  The March of the Void (~97.6 BPM, C Minor)",
        color=fg, fontsize=14.5, fontweight="bold", y=0.962,
    )
    fig.text(
        0.5, 0.927,
        "仿原版 FMOD .bank (The Queen + Test Subject) 7 分轨无缝状态机 · QOA 压缩 · 单一全局增益保留天然阶段动态爬坡",
        ha="center", color=sub_fg, fontsize=10.0,
    )

    # Panel 1 (top full width): Master RMS envelope + bar-locked slice map
    ax1 = fig.add_subplot(gs[0, :], facecolor=bg_ax)
    mono = eq_master.mean(axis=1)
    hop = int(0.10 * SAMPLE_RATE)
    win = int(0.40 * SAMPLE_RATE)
    n_pts = (len(mono) - win) // hop
    times = np.arange(n_pts) * 0.10 + 0.20
    rms_db = np.array([
        20.0 * np.log10(np.sqrt(np.mean(mono[i * hop : i * hop + win] ** 2)) + 1e-12)
        for i in range(n_pts)
    ])

    zones = [
        (T_START, T_MOON_START, "#3B5B8C", "Intro\n(8b · 20.0s)\n[Dawn/Rise源]"),
        (T_MOON_START, T_MOON_END, "#4D8EC4", "P1 月 Moon Loop\n(16b · 39.9s)\nA1+A2 庄严行军"),
        (T_SUN_START, T_SUN_END, "#D9822B", "P2 日 Sun Loop\n(16b · 39.4s)\nB1 管风琴铜管 + B2 攀升"),
        (T_ECL_C1_START, T_ECL_C1_END, "#B83B5E", "P3 曀 C1 猛攻\n(8b · 19.7s)"),
        (T_SYZYGY_START, T_SYZYGY_END, "#7E57C2", "朔望暂停 Hold\n(4b · 9.8s)\n悬停管风琴"),
        (T_ECL_C2_START, T_ECL_C2_END, "#D62839", "P3 曀 C2\n(4b · 9.8s)"),
        (T_ECL_C2_END, T_STINGER_END, "#607D8B", "尾音\n2.8s"),
    ]
    for a, b, col, label in zones:
        ax1.axvspan(a, b, color=col, alpha=0.22, lw=0)
        ax1.axvline(a, color=col, alpha=0.80, lw=1.2, ls="--")
        ax1.text((a + b) * 0.5, -9.2, label, color=fg, fontsize=8.4, ha="center", va="top",
                 bbox=dict(boxstyle="round,pad=0.22", facecolor="#0E1117", edgecolor=col, alpha=0.82, lw=0.9))

    # Highlight sub-derived regions
    ax1.axvspan(0.24, 10.16, ymin=0.0, ymax=0.14, color="#7FB3D5", alpha=0.55)
    ax1.text(5.2, -38.0, "Dawn Hold (LPF 780Hz)", color="#D6EAF8", fontsize=7.3, ha="center", va="bottom")
    ax1.axvspan(T_SUNRISE_1B, T_MOON_START, ymin=0.0, ymax=0.14, color="#F5B041", alpha=0.75)
    ax1.text(18.95, -38.0, "Rise", color="#FEF5E7", fontsize=7.0, ha="center", va="bottom")
    ax1.axvspan(T_STINGER_START, T_STINGER_END, ymin=0.0, ymax=0.14, color="#AEB6BF", alpha=0.65)
    ax1.text(138.9, -38.0, "Stinger", color="#F4F6F7", fontsize=7.0, ha="center", va="bottom")

    ax1.plot(times, rms_db, color="#F8FAFC", lw=1.35, alpha=0.95, label="母带短时 RMS (0.4s 窗)")
    ax1.fill_between(times, -42, rms_db, color="#58A6FF", alpha=0.12)
    ax1.set_xlim(0, 142.0)
    ax1.set_ylim(-40, -7.5)
    ax1.set_ylabel("RMS (dBFS)", color=fg, fontsize=9.5)
    ax1.set_xlabel("母带时间轴 (秒)", color=sub_fg, fontsize=9)
    ax1.set_title("1. 原曲小节锁定切片总览（全部落于 4 小节整倍数强拍）", color=fg, fontsize=11, loc="left", pad=6)
    ax1.tick_params(colors=sub_fg, labelsize=8.5)
    ax1.grid(axis="y", color="#2B3445", ls=":", lw=0.7)
    for sp in ax1.spines.values():
        sp.set_color("#2B3445")

    # Panel 2 (mid left): Log spectrogram of EQ master
    ax2 = fig.add_subplot(gs[1, 0], facecolor=bg_ax)
    f, t_sp, Z = stft(mono, fs=SAMPLE_RATE, nperseg=2048, noverlap=1536)
    db_sp = 20.0 * np.log10(np.abs(Z) + 1e-7)
    f_mask = f <= 16000
    im = ax2.pcolormesh(t_sp, f[f_mask] / 1000.0, db_sp[f_mask], shading="auto",
                        cmap="magma", vmin=-92, vmax=-26)
    for a, _, col, _ in zones:
        ax2.axvline(a, color="#FFFFFF", alpha=0.45, lw=0.85, ls="--")
    ax2.axhline(13.0, color="#58A6FF", alpha=0.65, lw=0.9, ls=":")
    ax2.text(2.0, 13.4, "母带柔顺 LPF 13 kHz (Air ≈ 0.01%)", color="#A5D6FF", fontsize=7.8)
    ax2.set_xlim(0, 141.6)
    ax2.set_ylim(0, 16.0)
    ax2.set_ylabel("频率 (kHz)", color=fg, fontsize=9.5)
    ax2.set_xlabel("时间 (秒)", color=sub_fg, fontsize=9)
    ax2.set_title("2. 母带 EQ 后 STFT 频谱图 (0–16 kHz)", color=fg, fontsize=11, loc="left", pad=6)
    ax2.tick_params(colors=sub_fg, labelsize=8.5)
    cbar = fig.colorbar(im, ax=ax2, pad=0.015, fraction=0.03)
    cbar.ax.tick_params(colors=sub_fg, labelsize=7.5)
    for sp in ax2.spines.values():
        sp.set_color("#2B3445")

    # Panel 3 (mid right): Raw vs EQ spectral balance comparison
    ax3 = fig.add_subplot(gs[1, 1], facecolor=bg_ax)
    def avg_spec(sig: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
        m = sig.mean(axis=1)
        nfft = 16384
        w = np.hanning(nfft)
        acc = np.zeros(nfft // 2 + 1)
        cnt = 0
        for i in range(0, len(m) - nfft, 8192):
            acc += np.abs(np.fft.rfft(m[i : i + nfft] * w)) ** 2
            cnt += 1
        acc /= max(cnt, 1)
        freqs = np.fft.rfftfreq(nfft, 1.0 / SAMPLE_RATE)
        return freqs, 10.0 * np.log10(acc / (np.max(acc) + 1e-18) + 1e-12)

    fr, sp_raw = avg_spec(raw_master)
    _, sp_eq = avg_spec(eq_master)
    valid = (fr >= 25) & (fr <= 20000)
    ax3.semilogx(fr[valid], sp_raw[valid], color="#94A3B8", lw=1.15, alpha=0.80, label="原始 Suno V6 (Air 0.14%, Cent 2338Hz)")
    ax3.semilogx(fr[valid], sp_eq[valid], color="#F59E0B", lw=1.6, label="原版风格 EQ 后 (Air 0.01%, Cent 1308Hz)")
    ax3.axvspan(60, 150, color="#3B82F6", alpha=0.12)
    ax3.axvspan(8000, 20000, color="#EF4444", alpha=0.10)
    ax3.text(95, -28.0, "+2.0 dB\n暖低频", color="#93C5FD", fontsize=7.8, ha="center",
             bbox=dict(boxstyle="round,pad=0.2", facecolor="#0E1117", edgecolor="#3B82F6", alpha=0.88, lw=0.7))
    ax3.text(12600, -24.0, "削减 AI\n超高频毛刺", color="#FCA5A5", fontsize=7.5, ha="center",
             bbox=dict(boxstyle="round,pad=0.2", facecolor="#0E1117", edgecolor="#EF4444", alpha=0.88, lw=0.7))
    ax3.set_xlim(25, 20000)
    ax3.set_ylim(-68, 2)
    ax3.set_xticks([30, 60, 150, 400, 1000, 3000, 8000, 16000])
    ax3.set_xticklabels(["30", "60", "150", "400", "1k", "3k", "8k", "16k"])
    ax3.set_xlabel("频率 (Hz, 对数)", color=sub_fg, fontsize=9)
    ax3.set_ylabel("相对功率 (dB)", color=fg, fontsize=9.5)
    ax3.set_title("3. 声学包络校准（对齐原版 Clark Aboud 基线）", color=fg, fontsize=11, loc="left", pad=6)
    ax3.legend(loc="lower left", fontsize=8.0, facecolor="#0E1117", edgecolor="#2B3445", labelcolor=fg)
    ax3.tick_params(colors=sub_fg, labelsize=8.5)
    ax3.grid(True, which="major", color="#2B3445", ls=":", lw=0.7)
    for sp in ax3.spines.values():
        sp.set_color("#2B3445")

    # Panel 4 (bottom left): Per-stem phase loudness & dynamic ramp bar chart
    ax4 = fig.add_subplot(gs[2, 0], facecolor=bg_ax)
    labels = [s[1] for s in stem_metrics]
    rms_vals = [s[2]["rms"] for s in stem_metrics]
    pk_vals = [s[2]["peak"] for s in stem_metrics]
    durs = [s[2]["dur"] for s in stem_metrics]
    colors = ["#4D8EC4", "#7FB3D5", "#F5B041", "#D9822B", "#7E57C2", "#D62839", "#607D8B"]
    xp = np.arange(len(labels))
    bars = ax4.bar(xp, [v + 36.0 for v in rms_vals], bottom=-36.0, width=0.58, color=colors, alpha=0.88, edgecolor="#E6EDF3", lw=0.7)
    ax4.scatter(xp, pk_vals, color="#FDE047", s=34, zorder=5, label="峰值 Peak (dBFS)")
    ax4.axhline(-20.0, color="#34D399", ls="--", lw=1.0, alpha=0.72, zorder=2, label="Mod Boss 响度基线 (-20.0 dBFS)")
    for i, (r, p, d) in enumerate(zip(rms_vals, pk_vals, durs)):
        ax4.text(i, r + 0.70, f"{r:.1f} dB\n({d:.1f}s)", color=fg, fontsize=7.6, ha="center", va="bottom", zorder=7,
                 bbox=dict(boxstyle="round,pad=0.16", facecolor="#0E1117", edgecolor="#2B3445", alpha=0.92, lw=0.5))
    ax4.set_xticks(xp)
    ax4.set_xticklabels(labels, fontsize=8.2, color=fg)
    ax4.set_ylim(-35.0, -1.5)
    ax4.set_ylabel("电平 (dBFS)", color=fg, fontsize=9.5)
    ax4.set_title("4. 七分轨响度爬坡（游戏内以 -4.5 dB 播放，为战斗 SFX 留足余量）", color=fg, fontsize=11, loc="left", pad=6)
    ax4.legend(loc="upper right", fontsize=7.8, facecolor="#0E1117", edgecolor="#2B3445", labelcolor=fg)
    ax4.tick_params(colors=sub_fg, labelsize=8.2)
    ax4.grid(axis="y", color="#2B3445", ls=":", lw=0.7)
    for sp in ax4.spines.values():
        sp.set_color("#2B3445")

    # Panel 5 (bottom right): FMOD-style State Machine schematic
    ax5 = fig.add_subplot(gs[2, 1], facecolor=bg_ax)
    ax5.set_xlim(0, 10)
    ax5.set_ylim(0, 5.2)
    ax5.axis("off")
    ax5.set_title("5. sun_and_moon_progress 状态机（0 → 5）", color=fg, fontsize=11, loc="left", pad=6)

    nodes = [
        (0.3, 3.35, 2.7, 1.32, "#4D8EC4", "0: Moon (P1)\nIntro 20s → Loop 39.9s\n[0 缝 loop_begin]"),
        (3.65, 3.35, 2.7, 1.32, "#5D99C6", "1: DawnHold\n月落 / 黎明休整回合\n[LPF 760Hz · -27.5dB]"),
        (7.0, 3.35, 2.7, 1.32, "#D9822B", "2: Sun (P2)\nRise 2.5s → Loop 39.4s\n[管风琴与铜管主调]"),
        (0.3, 0.72, 2.7, 1.32, "#7E57C2", "3: SyzygyHold\n日蚀预警 / 朔望汇聚\n[悬停和弦 + 专线闪避]"),
        (3.65, 0.72, 2.7, 1.32, "#D62839", "4: Eclipse (P3)\nC2 9.8s + C1 19.7s\n[钻石闪光瞬时切入]"),
        (7.0, 0.72, 2.7, 1.32, "#607D8B", "5: DefeatStinger\n终结尾奏 5.3s\n[自然残响 · 离房即停]"),
    ]
    for x0, y0, w, h, col, txt in nodes:
        box = FancyBboxPatch((x0, y0), w, h, boxstyle="round,pad=0.12,rounding_size=0.18",
                             facecolor="#1A2230", edgecolor=col, lw=1.8, zorder=3)
        ax5.add_patch(box)
        ax5.text(x0 + w * 0.5, y0 + h * 0.5, txt, color=fg, fontsize=7.6, ha="center", va="center", linespacing=1.35, zorder=4)

    arrow_kw = dict(arrowstyle="-|>,head_width=0.22,head_length=0.3", color="#CBD5E1", lw=1.3)
    ax5.annotate("", xy=(3.52, 4.01), xytext=(3.12, 4.01), arrowprops=arrow_kw)
    ax5.annotate("", xy=(6.87, 4.01), xytext=(6.47, 4.01), arrowprops=arrow_kw)
    # Clean routed dogleg through center lane y=2.69 between row 1 (y=3.23) and row 2 (y=2.16)
    ax5.plot([8.35, 8.35, 1.65], [3.22, 2.69, 2.69], color="#A78BFA", lw=1.3, ls="--", zorder=2)
    ax5.annotate("", xy=(1.65, 2.18), xytext=(1.65, 2.71),
                 arrowprops=dict(arrowstyle="-|>,head_width=0.22,head_length=0.3", color="#A78BFA", lw=1.3))
    ax5.annotate("", xy=(3.52, 1.38), xytext=(3.12, 1.38), arrowprops=arrow_kw)
    ax5.annotate("", xy=(6.87, 1.38), xytext=(6.47, 1.38), arrowprops=arrow_kw)
    ax5.text(5.0, 2.69, "日 HP=0 预警 / 汇聚 (3.6s)", color="#DDD6FE", fontsize=7.3, ha="center", va="center", zorder=5,
             bbox=dict(boxstyle="round,pad=0.18", facecolor="#141923", edgecolor="#7E57C2", lw=0.8))
    ax5.text(5.0, 0.22, "支持：拍点量化切段 · 独立总线 ThingsSunAndMoonBgm (LPF+Duck) · 实时开关按存活 Boss 断点续播",
             color=sub_fg, fontsize=7.3, ha="center")

    out_path.parent.mkdir(parents=True, exist_ok=True)
    fig.savefig(out_path, dpi=140, facecolor=bg_fig)
    plt.close(fig)


def main() -> int:
    parser = argparse.ArgumentParser(description="Prepare Sun & Moon phased Boss BGM stems.")
    parser.add_argument("--render-audition", type=Path, default=None, help="Export seam-audition MP3 reels to directory.")
    parser.add_argument("--render-chart", action="store_true", help="Render docs/previews architecture PNG chart.")
    args = parser.parse_args()

    ensure_master()
    raw = load_pcm(MASTER_PATH)
    master = apply_vanilla_master_eq(raw)

    raw_m = measure_metrics(raw)
    eq_m = measure_metrics(master)
    print(
        f"MASTER_EQ raw(rms={raw_m['rms']:.1f},pk={raw_m['peak']:.1f},cent={raw_m['cent']:.0f}Hz,"
        f"bass={raw_m['bass_pct']:.1f}%,air={raw_m['air_pct']:.3f}%) -> "
        f"eq(rms={eq_m['rms']:.1f},pk={eq_m['peak']:.1f},cent={eq_m['cent']:.0f}Hz,"
        f"bass={eq_m['bass_pct']:.1f}%,air={eq_m['air_pct']:.3f}%)"
    )

    intro_moon, moon_loop_begin = build_intro_plus_moon(master)
    dawn_hold = build_dawn_hold(master)
    sunrise_transit = build_sunrise_transit(master)
    sun_loop = build_sun_loop(master)
    syzygy_hold = build_syzygy_hold(master)
    eclipse_loop = build_eclipse_loop(master, order="C2_C1")
    defeat_stinger = build_defeat_stinger(master)

    specs = [
        ("sun_and_moon_boss_theme.wav", "P1 月\n(Intro+Loop)", intro_moon, "smbm", True, moon_loop_begin, -1),
        ("sun_and_moon_dawn_hold.wav", "Dawn\nHold", dawn_hold, "smdh", True, 0, -1),
        ("sun_and_moon_sunrise_transit.wav", "Sunrise\nTransit", sunrise_transit, "smsr", False, 0, -1),
        ("sun_and_moon_sun_loop.wav", "P2 日\nLoop", sun_loop, "smsl", True, 0, -1),
        ("sun_and_moon_syzygy_hold.wav", "Syzygy\nHold", syzygy_hold, "smsz", True, 0, -1),
        ("sun_and_moon_eclipse_loop.wav", "P3 曀\nLoop", eclipse_loop, "smel", True, 0, -1),
        ("sun_and_moon_defeat_stinger.wav", "Defeat\nStinger", defeat_stinger, "smds", False, 0, -1),
    ]

    stems_map: dict[str, np.ndarray] = {}
    chart_metrics: list[tuple[str, str, dict[str, float]]] = []
    total_sec = 0.0
    for filename, short_label, data, uid_prefix, loop, lb, le in specs:
        out_path = OUT_DIR / filename
        jump = write_godot_wav(out_path, data, uid_prefix, loop=loop, loop_begin=lb, loop_end=le)
        m = measure_metrics(data)
        total_sec += m["dur"]
        stems_map[filename] = data
        chart_metrics.append((filename, short_label, m))
        extra = f" loop_begin={lb}({lb/SAMPLE_RATE:.3f}s)" if lb > 0 else ""
        if filename == "sun_and_moon_boss_theme.wav":
            mb_rms = measure_metrics(data[lb:])["rms"]
            extra += f" moon_body_rms={mb_rms:.1f}dB"
        print(
            f"  {filename:34s} {'LOOP' if loop else 'ONCE':4s} "
            f"dur={m['dur']:6.3f}s ({int(m['frames']):7d}f) "
            f"rms={m['rms']:5.1f}dB pk={m['peak']:5.1f}dB crest={m['crest']:4.1f}dB "
            f"cent={m['cent']:4.0f}Hz air={m['air_pct']:.3f}% jump={jump}{extra}"
        )

    print(f"SUN_AND_MOON_MUSIC_READY count={len(specs)} total_dur={total_sec:.2f}s moon_loop_begin={moon_loop_begin}")

    if args.render_audition is not None:
        eclipse_alt = build_eclipse_loop(master, order="C1_C2")
        render_audition_reels(args.render_audition, stems_map, moon_loop_begin, eclipse_alt)
        print(f"AUDITION_REELS_WRITTEN dir={args.render_audition}")

    if args.render_chart:
        render_architecture_chart(raw, master, chart_metrics, CHART_PATH)
        print(f"CHART_WRITTEN path={CHART_PATH}")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
