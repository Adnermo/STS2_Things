#!/usr/bin/env python3
"""Compose & render 3 grand, dry-piano Leitmotif Skeleton Demos (48kHz/24-bit WAV + Type-1 MIDI)
for ThingsImaginationBeast (想象之兽 · 8-Form Adaptive Boss BGM Hub for Suno V6 Cover).

Outputs (inside source_assets/, safely ignored by Godot PCK via .gdignore):
  - source_assets/music/imagination_beast/leitmotif_demos/
      demo_A_starry_waltz_132bpm_3-4_Em.{wav,mid}
      demo_B_cathedral_march_108bpm_4-4_Dm.{wav,mid}
      demo_C_prism_tide_126bpm_6-8_Fsm.{wav,mid}

Each WAV is intentionally DRY (minimal soundboard body, zero muddy hall wash), strictly locked
to an exact BPM & integer bar grid, with crisp left/right hand separation so Suno V6 Cover locks
onto the exact melody, bassline, and bar boundaries across all 8 art-style genres.
"""
from __future__ import annotations

import math
import struct
import wave
from dataclasses import dataclass
from pathlib import Path
from typing import Dict, List, Sequence, Tuple

import numpy as np
from scipy import signal

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / "source_assets" / "music" / "imagination_beast" / "leitmotif_demos"
SR = 48_000
TPQ = 480  # MIDI ticks per quarter note


# ---------------------------------------------------------------------------
# Pure-Python Standard MIDI File (SMF Format 1) Writer
# ---------------------------------------------------------------------------
def _varlen(val: int) -> bytes:
    val = max(0, int(val))
    buf = [val & 0x7F]
    val >>= 7
    while val:
        buf.append((val & 0x7F) | 0x80)
        val >>= 7
    return bytes(reversed(buf))


def _meta(delta: int, mtype: int, payload: bytes) -> bytes:
    return _varlen(delta) + bytes([0xFF, mtype]) + _varlen(len(payload)) + payload


def _encode_track(events: List[Tuple[int, int, bytes]]) -> bytes:
    """events: list of (abs_tick, sort_prio, raw_msg_bytes)."""
    events_sorted = sorted(events, key=lambda e: (e[0], e[1]))
    out = bytearray()
    prev = 0
    for tick, _prio, msg in events_sorted:
        out.extend(_varlen(max(0, tick - prev)))
        out.extend(msg)
        prev = tick
    out.extend(_meta(0, 0x2F, b""))  # End of track
    return b"MTrk" + struct.pack(">I", len(out)) + bytes(out)


@dataclass(frozen=True)
class Note:
    midi: int
    start_q: float  # start in quarter-note beats
    dur_q: float    # duration in quarter-note beats
    vel: int        # 1..127
    track: str      # "melody" | "harmony" | "bass"
    pedal: bool = True


def write_midi(
    path: Path,
    title: str,
    bpm_quarter: float,
    ts_num: int,
    ts_den: int,
    notes: Sequence[Note],
    markers: Sequence[Tuple[float, str]] = (),
) -> None:
    tempo_us = int(round(60_000_000.0 / bpm_quarter))
    den_pow = int(round(math.log2(ts_den)))
    clocks = 24 if ts_den == 4 else 36

    t0: List[Tuple[int, int, bytes]] = [
        (0, 0, bytes([0xFF, 0x03]) + _varlen(len(title.encode())) + title.encode()),
        (0, 1, bytes([0xFF, 0x51, 0x03]) + tempo_us.to_bytes(3, "big")),
        (0, 2, bytes([0xFF, 0x58, 0x04, ts_num, den_pow, clocks, 8])),
    ]
    for q_pos, label in markers:
        raw_l = label.encode("utf-8")
        t0.append((int(round(q_pos * TPQ)), 3, bytes([0xFF, 0x06]) + _varlen(len(raw_l)) + raw_l))

    tracks_bytes = [_encode_track(t0)]
    role_order = [("melody", "Lead Melody", 0), ("harmony", "Inner Harmony", 1), ("bass", "Bass Anchor", 2)]
    for role, rname, ch in role_order:
        evs: List[Tuple[int, int, bytes]] = [
            (0, 0, bytes([0xFF, 0x03]) + _varlen(len(rname)) + rname.encode()),
            (0, 1, bytes([0xC0 | ch, 0])),  # Acoustic Grand Piano (GM 0)
        ]
        for n in notes:
            if n.track != role:
                continue
            s_tick = int(round(n.start_q * TPQ))
            e_tick = max(s_tick + 12, int(round((n.start_q + n.dur_q) * TPQ)))
            vel = max(1, min(127, int(n.vel)))
            evs.append((s_tick, 2, bytes([0x90 | ch, n.midi, vel])))
            evs.append((e_tick, 1, bytes([0x80 | ch, n.midi, 0])))
        tracks_bytes.append(_encode_track(evs))

    header = b"MThd" + struct.pack(">IHHH", 6, 1, len(tracks_bytes), TPQ)
    path.write_bytes(header + b"".join(tracks_bytes))


# ---------------------------------------------------------------------------
# Physically-Inspired Dry Concert Grand Piano Synthesizer (Pure NumPy/SciPy)
# ---------------------------------------------------------------------------
def midi_to_hz(m: int) -> float:
    return 440.0 * (2.0 ** ((m - 69) / 12.0))


class DryGrandPiano:
    """Warm, articulate, zero-mud acoustic grand piano tuned for Suno Cover dry skeletons.

    Features:
      - Stiff-string inharmonicity f_k = k * f0 * sqrt(1 + B * k^2)
      - Triple-string micro-detuning above bass register for organic acoustic beat
      - Velocity-mapped hammer-felt low-pass & crisp wooden attack knock
      - Natural key-register decay & damper release curve
      - Subtle stereo position across keyboard (low slightly left, high slightly right)
    """

    def __init__(self, sr: int = SR, seed: int = 20261205) -> None:
        self.sr = sr
        self.rng = np.random.default_rng(seed)
        self._cache: Dict[Tuple[int, int, int], np.ndarray] = {}
        # Precompute gentle soundboard body tilt filter (warm woody Steinway core, soft >5.6kHz)
        self._lp_sos = signal.butter(2, 5600.0 / (0.5 * sr), btype="low", output="sos")
        self._hp_sos = signal.butter(2, 28.0 / (0.5 * sr), btype="high", output="sos")

    def synth_note(self, midi: int, hold_s: float, vel: int, release_s: float = 0.24) -> np.ndarray:
        vel_q = max(16, min(127, int(round(vel / 4.0) * 4)))
        hold_ms = max(40, int(round(hold_s * 1000 / 10) * 10))
        rel_ms = max(60, int(round(release_s * 1000 / 20) * 20))
        key = (midi, vel_q, hold_ms * 1000 + rel_ms)
        if key in self._cache:
            return self._cache[key]

        f0 = midi_to_hz(midi)
        v = vel_q / 127.0
        hold = hold_ms / 1000.0
        rel = rel_ms / 1000.0
        total_s = hold + rel
        n_samp = int(round(total_s * self.sr))
        t = np.arange(n_samp, dtype=np.float32) / self.sr

        # Register-dependent inharmonicity B (authentic concert grand range)
        B = 0.00008 + 0.00048 * ((max(0, midi - 21) / 87.0) ** 2.6)
        if midi < 36:
            B += 0.00018 * ((36 - midi) / 15.0) ** 2

        # Register-dependent base decay time (authentic percussive concert grand envelope)
        base_tau = 2.55 * ((60.0 / max(24.0, float(midi))) ** 0.92)
        base_tau = float(np.clip(base_tau, 0.42, 5.2))

        # Strike brightness (warm felt grand: rich initial bloom that quickly mellows to woody core)
        max_hz = min(self.sr * 0.42, 1400.0 + 5200.0 * (v ** 1.45))
        n_partials = int(min(14, max(5, max_hz / max(f0, 25.0))))
        if midi < 44:
            n_partials = min(18, max(9, n_partials + 3))

        y = np.zeros(n_samp, dtype=np.float32)
        strike_pos = 1.0 / 7.5  # classic ~1/7 hammer strike suppresses 7th harmonic mud
        rolloff_exp = 2.35 - 0.55 * (v ** 0.9)

        for k in range(1, n_partials + 1):
            fk = f0 * k * math.sqrt(1.0 + B * k * k)
            if fk >= self.sr * 0.44:
                break
            comb = abs(math.sin(math.pi * k * strike_pos))
            comb = 0.25 + 0.75 * comb
            if midi < 44 and k == 1:
                amp = 0.68
            elif midi < 44 and k in (2, 3):
                amp = 0.95 / (k ** 0.85)
            else:
                amp = comb / (k ** rolloff_exp)
            # Warm Steinway-like wooden body around 180-450 Hz; gently tame reedy 1.8-4kHz nasal zone
            if 180 <= fk <= 460:
                amp *= 1.24
            elif fk > 1700:
                amp *= 0.72 / (1.0 + (fk - 1700.0) / 2600.0)

            # Fast upper-harmonic decay = genuine felt hammer strike, NOT organ/harpsichord sustain!
            tau_k = base_tau / (1.0 + 1.55 * ((k - 1) ** 1.48))
            tau_prompt = max(0.018, tau_k * (0.22 if k <= 2 else 0.14))
            # Prompt strike dominates initial drop; warm fundamental/2nd partial carry singing tail
            after_w = 0.34 if k == 1 else (0.24 if k == 2 else max(0.04, 0.16 / k))
            env_k = (1.0 - after_w) * np.exp(-t / tau_prompt) + after_w * np.exp(-t / max(tau_k, 0.03))

            phase0 = float(self.rng.uniform(0.0, 2.0 * math.pi))
            if midi >= 40 and k <= 5:
                det_hz = 0.11 + 0.035 * k + (midi - 40) * 0.004
                wave_k = (
                    0.58 * np.sin(2.0 * math.pi * fk * t + phase0)
                    + 0.21 * np.sin(2.0 * math.pi * (fk + det_hz) * t + phase0 + 0.8)
                    + 0.21 * np.sin(2.0 * math.pi * (fk - det_hz * 0.88) * t + phase0 + 2.1)
                )
            else:
                wave_k = np.sin(2.0 * math.pi * fk * t + phase0)

            y += (amp * env_k * wave_k).astype(np.float32)

        # Crisp piano hammer attack ramp (1.2ms loud -> 4.2ms soft)
        atk_s = 0.0042 - 0.0030 * v
        n_atk = max(6, int(round(atk_s * self.sr)))
        if n_atk < n_samp:
            ramp = 0.5 - 0.5 * np.cos(np.linspace(0.0, math.pi, n_atk, dtype=np.float32))
            y[:n_atk] *= ramp

        # Warm wooden felt-hammer strike knock + brief transient bloom (no buzz)
        thump_n = min(n_samp, int(0.036 * self.sr))
        if thump_n > 16:
            nt = np.arange(thump_n, dtype=np.float32) / self.sr
            noise = self.rng.standard_normal(thump_n).astype(np.float32)
            lo_hz = max(90.0, min(600.0, 140.0 + 7.5 * max(0, midi - 32)))
            hi_hz = min(3800.0, lo_hz * 3.6 + 320.0)
            sos_t = signal.butter(2, [lo_hz / (0.5 * self.sr), hi_hz / (0.5 * self.sr)], btype="band", output="sos")
            felt = signal.sosfilt(sos_t, noise).astype(np.float32)
            felt *= np.exp(-nt / 0.0075)
            y[:thump_n] += felt * (0.22 * (v ** 1.35))

        # Damper release envelope
        n_hold = min(n_samp, int(round(hold * self.sr)))
        n_rel = n_samp - n_hold
        if n_rel > 0:
            rt = np.linspace(0.0, 1.0, n_rel, dtype=np.float32)
            damper = np.exp(-5.4 * rt) * (0.5 + 0.5 * np.cos(math.pi * rt))
            y[n_hold:] *= damper

        # Dynamic velocity response (grand piano pp vs ff contrast)
        pk = float(np.max(np.abs(y)) + 1e-9)
        y = y / pk * (0.12 + 0.88 * (v ** 1.65))
        if len(self._cache) < 2500:
            self._cache[key] = y
        return y

    def render(
        self,
        notes: Sequence[Note],
        bpm_quarter: float,
        total_quarters: float,
        pedal_bars: Sequence[float] = (),
        role_gains: Dict[str, float] | None = None,
    ) -> np.ndarray:
        q_sec = 60.0 / bpm_quarter
        loop_samples = int(round(total_quarters * q_sec * self.sr))
        tail_samples = int(round(2.4 * self.sr))
        buf = np.zeros((loop_samples + tail_samples, 2), dtype=np.float64)

        if role_gains is None:
            # Melody slightly forward so Suno immediately identifies the primary leitmotif!
            role_gains = {"melody": 1.18, "harmony": 0.56, "bass": 0.88}

        pedal_list = sorted(pedal_bars)

        def next_pedal_q(q_start: float, q_end: float) -> float:
            for pq in pedal_list:
                if pq > q_start + 0.04:
                    return max(q_end, pq - 0.04)
            return q_end

        for n in notes:
            start_s = n.start_q * q_sec
            # Very tiny organic humanization for realism while keeping exact beat grid (<3ms)
            if n.track == "harmony":
                start_s += float(self.rng.uniform(0.0, 0.0025))
            end_q = n.start_q + n.dur_q
            if n.pedal and pedal_list:
                eff_end_q = min(end_q + 2.5, next_pedal_q(n.start_q, end_q))
            else:
                eff_end_q = end_q
            hold_s = max(0.05, (eff_end_q - n.start_q) * q_sec)
            rel_s = 0.28 if n.track == "melody" else (0.22 if n.track == "bass" else 0.18)

            mono = self.synth_note(n.midi, hold_s, n.vel, release_s=rel_s)
            g = role_gains.get(n.track, 0.8)

            # Natural pianist perspective stereo width (narrow & clean for dry guide stem)
            pan = float(np.clip((n.midi - 60.0) / 56.0, -0.42, 0.42))
            if n.track == "melody":
                pan *= 0.35  # keep lead melody strong near center!
            angle = (pan + 1.0) * math.pi * 0.25
            gl, gr = g * math.cos(angle), g * math.sin(angle)

            i0 = int(round(start_s * self.sr))
            i1 = min(len(buf), i0 + len(mono))
            if i1 > i0:
                seg = mono[: i1 - i0]
                buf[i0:i1, 0] += seg * gl
                buf[i0:i1, 1] += seg * gr

        # Wrap resonant loop tail cleanly back into start so the WAV loops seamlessly!
        tail = buf[loop_samples:].copy()
        tf = len(tail)
        fade = (0.5 + 0.5 * np.cos(np.linspace(0.0, math.pi, tf)))[:, None]
        out = buf[:loop_samples].copy()
        wrap_n = min(tf, loop_samples)
        out[:wrap_n] += tail[:wrap_n] * fade[:wrap_n] * 0.45

        # Tiny ultra-dry studio wood early reflections (8ms, 15ms, 23ms, -21 dB) -> natural piano body, NO hall wash!
        dry = out.copy()
        for d_ms, amp_l, amp_r in ((8.5, 0.055, 0.025), (15.2, 0.022, 0.048), (24.0, 0.028, 0.024)):
            d_n = int(round(d_ms * 0.001 * self.sr))
            if d_n < len(out):
                out[d_n:, 0] += dry[:-d_n, 1] * amp_l
                out[d_n:, 1] += dry[:-d_n, 0] * amp_r

        # Clean low/high shelving
        out[:, 0] = signal.sosfilt(self._hp_sos, signal.sosfilt(self._lp_sos, out[:, 0]))
        out[:, 1] = signal.sosfilt(self._hp_sos, signal.sosfilt(self._lp_sos, out[:, 1]))
        out -= np.mean(out, axis=0, keepdims=True)

        # Gentle acoustic mastering: preserve high dynamic Crest (~16-18 dB like real piano & STS2!)
        rms = float(np.sqrt(np.mean(out ** 2)) + 1e-12)
        target_rms = 10.0 ** (-17.5 / 20.0)
        gain = target_rms / rms
        out *= gain
        ceil = 10.0 ** (-1.2 / 20.0)
        pk = float(np.max(np.abs(out)) + 1e-12)
        if pk > ceil:
            thresh = ceil * 0.84
            mag = np.abs(out)
            over = mag > thresh
            out[over] = np.sign(out[over]) * (
                thresh + (ceil - thresh) * np.tanh((mag[over] - thresh) / (ceil - thresh))
            )

        # 4ms micro declick edges
        ramp_n = int(round(0.004 * self.sr))
        r = (0.5 - 0.5 * np.cos(np.linspace(0.0, math.pi, ramp_n)))[:, None]
        out[:ramp_n] *= r
        out[-ramp_n:] *= r[::-1]
        return out


def write_wav_24bit(path: Path, stereo: np.ndarray, sr: int = SR) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    clipped = np.clip(stereo, -1.0, 1.0)
    i32 = np.round(clipped * 8388607.0).astype("<i4")
    raw = i32.view(np.uint8).reshape(-1, 4)[:, :3].tobytes()
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(3)  # 24-bit PCM
        w.setframerate(sr)
        w.writeframes(raw)


def _m(name: str) -> int:
    """Convert pitch name like 'E4', 'F#5', 'Bb2', 'C#3' to MIDI number."""
    base = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}[name[0].upper()]
    i = 1
    if len(name) > 2 and name[1] in ("#", "b"):
        base += 1 if name[1] == "#" else -1
        i = 2
    elif len(name) == 2 and name[1] in ("#", "b"):
        raise ValueError(name)
    octv = int(name[i:])
    return (octv + 1) * 12 + base


# ===========================================================================
# DEMO A: 星穹巨鲸 · 宏伟三拍宇宙圆舞曲 (132 BPM, 3/4, E minor, 32 bars = 43.64s)
# Iconic head motif: E - G - B | C - B A | G - F# E | F# - D#
# ===========================================================================
def build_demo_a() -> Tuple[str, float, int, int, float, List[Note], List[float], List[Tuple[float, str]]]:
    bpm = 132.0
    bpb = 3.0  # 3/4
    notes: List[Note] = []
    pedals: List[float] = []

    def add_mel(bar: int, seq: Sequence[Tuple[float, float, str, int]], oct_double: int = 0) -> None:
        base_q = bar * bpb
        for off, dur, pitch, vel in seq:
            p = _m(pitch)
            notes.append(Note(p, base_q + off, dur, vel, "melody"))
            if oct_double != 0:
                notes.append(Note(p + 12 * oct_double, base_q + off, dur, max(36, vel - 12), "melody"))

    def add_waltz_bar(bar: int, root: str, chord: Sequence[str], style: str, vel_b: int, vel_c: int) -> None:
        q = bar * bpb
        pedals.append(q)
        r = _m(root)
        cs = [_m(x) for x in chord]
        if style == "solemn":
            notes.append(Note(r, q, 2.8, vel_b, "bass"))
            notes.append(Note(r + 12, q, 2.6, vel_b - 10, "bass"))
            for c in cs:
                notes.append(Note(c, q + 1.0, 0.9, vel_c, "harmony"))
                notes.append(Note(c, q + 2.0, 0.85, vel_c - 8, "harmony"))
        elif style == "surge":
            # Sweeping Rachmaninoff-like 8th-note rising waltz arpeggio
            notes.append(Note(r, q, 2.85, vel_b, "bass"))
            notes.append(Note(r + 12, q, 2.6, vel_b - 6, "bass"))
            arp = [cs[0], cs[1], cs[2], cs[1] + 12 if len(cs) < 4 else cs[3], cs[2]]
            for k, p in enumerate(arp):
                notes.append(Note(p, q + 0.5 * (k + 1), 0.75, vel_c + (4 if k == 2 else 0), "harmony"))
        elif style == "hemiola":
            # Dramatic 2-against-3 symphonic drive
            notes.append(Note(r, q, 1.45, vel_b, "bass"))
            notes.append(Note(r + 12, q, 1.4, vel_b - 8, "bass"))
            notes.append(Note(r, q + 1.5, 1.4, vel_b - 4, "bass"))
            for beat in (0.0, 1.5):
                for c in cs:
                    notes.append(Note(c, q + beat + 0.5, 0.85, vel_c, "harmony"))
        elif style == "climax":
            # Towering bass octave + full rolling 8th-note orchestral grand chords
            notes.append(Note(r - 12 if r >= 36 else r, q, 2.9, min(124, vel_b + 8), "bass"))
            notes.append(Note(r, q, 2.9, vel_b, "bass"))
            notes.append(Note(r + 7, q + 0.5, 1.2, vel_c + 4, "harmony"))
            for c in cs:
                notes.append(Note(c, q + 1.0, 0.95, vel_c + 6, "harmony"))
                notes.append(Note(c, q + 2.0, 0.9, vel_c, "harmony"))
            notes.append(Note(cs[-1] + 12, q + 1.5, 0.55, vel_c - 6, "harmony"))
            notes.append(Note(cs[1] + 12, q + 2.5, 0.45, vel_c - 8, "harmony"))
        elif style == "breath":
            notes.append(Note(r, q, 2.85, vel_b, "bass"))
            notes.append(Note(r + 12, q, 2.6, vel_b - 6, "bass"))
            for c in cs:
                notes.append(Note(c, q, 2.35, vel_c + 4, "harmony"))

    # --- Section A (Bars 0-7): Solemn, spacious cosmic statement ---
    prog_a = [
        ("E2", ["G3", "B3", "E4"]),
        ("C2", ["G3", "C4", "E4"]),
        ("A2", ["E3", "A3", "C4"]),
        ("B1", ["F#3", "B3", "D#4"]),
        ("E2", ["G3", "B3", "E4"]),
        ("C2", ["G3", "C4", "E4"]),
        ("A2", ["F#3", "A3", "C4"]),
        ("B1", ["F#3", "A3", "D#4"]),
    ]
    for i, (r, ch) in enumerate(prog_a):
        add_waltz_bar(i, r, ch, "breath" if i == 7 else "solemn", 74 if i < 4 else 80, 54 if i < 4 else 60)

    mel_a = [
        [(0.0, 1.45, "E4", 82), (1.5, 0.48, "G4", 78), (2.0, 0.98, "B4", 88)],
        [(0.0, 1.95, "C5", 94), (2.0, 0.48, "B4", 84), (2.5, 0.48, "A4", 80)],
        [(0.0, 1.45, "G4", 84), (1.5, 0.48, "F#4", 76), (2.0, 0.98, "E4", 78)],
        [(0.0, 1.95, "F#4", 82), (2.0, 0.92, "D#4", 74)],
        [(0.0, 1.45, "E4", 86), (1.5, 0.48, "B4", 90), (2.0, 0.98, "E5", 98)],
        [(0.0, 0.96, "D5", 92), (1.0, 0.96, "C5", 88), (2.0, 0.96, "B4", 86)],
        [(0.0, 1.45, "C5", 92), (1.5, 0.48, "B4", 84), (2.0, 0.96, "A4", 82)],
        [(0.0, 2.20, "B4", 90)],
    ]
    for i, seq in enumerate(mel_a):
        add_mel(i, seq)

    # --- Section A' (Bars 8-15): Broadening surging cosmic whale sweep ---
    prog_ap = [
        ("E2", ["B2", "E3", "G3", "B3"]),
        ("C2", ["G2", "C3", "E3", "B3"]),
        ("A2", ["E3", "A3", "C4", "E4"]),
        ("B1", ["F#2", "B2", "D#3", "A3"]),
        ("E2", ["B2", "E3", "G3", "B3"]),
        ("C2", ["G2", "C3", "E3", "G3"]),
        ("F#2", ["C3", "E3", "A3", "C4"]),
        ("B1", ["F#2", "B2", "D#3", "F#3"]),
    ]
    for i, (r, ch) in enumerate(prog_ap):
        add_waltz_bar(8 + i, r, ch, "surge", 88 + (i // 4) * 6, 66 + (i // 4) * 5)

    mel_ap = [
        [(0.0, 1.45, "E4", 94), (1.5, 0.48, "G4", 90), (2.0, 0.98, "B4", 98)],
        [(0.0, 1.95, "C5", 104), (2.0, 0.48, "B4", 94), (2.5, 0.48, "A4", 90)],
        [(0.0, 1.45, "G4", 94), (1.5, 0.48, "F#4", 88), (2.0, 0.98, "E4", 92)],
        [(0.0, 1.95, "F#4", 94), (2.0, 0.48, "A4", 90), (2.5, 0.48, "B4", 96)],
        [(0.0, 1.45, "E4", 96), (1.5, 0.48, "B4", 100), (2.0, 0.98, "E5", 108)],
        [(0.0, 1.45, "G5", 112), (1.5, 0.48, "F#5", 104), (2.0, 0.98, "E5", 102)],
        [(0.0, 1.45, "C5", 102), (1.5, 0.48, "D5", 98), (2.0, 0.98, "E5", 104)],
        [(0.0, 2.35, "D#5", 104), (2.5, 0.48, "E5", 96)],
    ]
    for i, seq in enumerate(mel_ap):
        add_mel(8 + i, seq, oct_double=1 if i in (4, 5) else 0)

    # --- Section B (Bars 16-23): Radiant G -> Neapolitan F major!! -> Dramatic climb ---
    prog_b = [
        ("G2", ["B2", "D3", "G3"]),
        ("D2", ["A2", "D3", "F#3"]),
        ("F2", ["A2", "C3", "F3"]),      # Neapolitan bII grandeur!
        ("E2", ["G#2", "B2", "D3"]),     # Chromatic dramatic turn to Am
        ("A2", ["C3", "E3", "A3"]),
        ("C2", ["E3", "G3", "C4"]),
        ("F#2", ["A2", "C3", "D#3"]),    # Diminished tension
        ("B1", ["F#2", "A2", "D#3"]),    # Dominant hold + breath
    ]
    for i, (r, ch) in enumerate(prog_b):
        st = "breath" if i == 7 else ("hemiola" if i in (2, 3, 6) else "surge")
        add_waltz_bar(16 + i, r, ch, st, 92 + i * 2, 70 + i * 2)

    mel_b = [
        [(0.0, 1.45, "D5", 100), (1.5, 0.48, "B4", 94), (2.0, 0.98, "G4", 96)],
        [(0.0, 1.95, "A4", 98), (2.0, 0.98, "D5", 104)],
        [(0.0, 1.45, "C5", 108), (1.5, 1.45, "F5", 112)],         # Neapolitan lift!
        [(0.0, 1.45, "E5", 108), (1.5, 1.45, "D5", 104)],
        [(0.0, 1.45, "C5", 106), (1.5, 0.48, "B4", 100), (2.0, 0.98, "A4", 102)],
        [(0.0, 1.45, "G4", 100), (1.5, 0.48, "C5", 106), (2.0, 0.98, "E5", 110)],
        [(0.0, 1.45, "F#5", 114), (1.5, 1.45, "A5", 118)],
        [(0.0, 2.05, "B5", 120)],  # Grand silent 1-beat intake before Climax!
    ]
    for i, seq in enumerate(mel_b):
        add_mel(16 + i, seq, oct_double=-1 if i >= 5 else 0)

    # --- Section C (Bars 24-31): Towering Octave Tutti Climax ---
    prog_c = [
        ("E2", ["G3", "B3", "E4"]),
        ("C2", ["G3", "C4", "E4"]),
        ("A2", ["E3", "A3", "C4"]),
        ("B1", ["F#3", "B3", "D#4"]),
        ("E2", ["G3", "B3", "E4"]),
        ("C2", ["G3", "C4", "E4"]),
        ("F#2", ["C3", "E3", "A3"]),
        ("B1", ["F#3", "A3", "D#4"]),
    ]
    for i, (r, ch) in enumerate(prog_c):
        add_waltz_bar(24 + i, r, ch, "breath" if i == 7 else "climax", 108, 84)

    mel_c = [
        [(0.0, 1.45, "E5", 114), (1.5, 0.48, "G5", 110), (2.0, 0.98, "B5", 118)],
        [(0.0, 1.95, "C6", 122), (2.0, 0.48, "B5", 114), (2.5, 0.48, "A5", 110)],
        [(0.0, 1.45, "G5", 114), (1.5, 0.48, "F#5", 108), (2.0, 0.98, "E5", 110)],
        [(0.0, 1.95, "F#5", 112), (2.0, 0.92, "D#5", 106)],
        [(0.0, 1.45, "E5", 116), (1.5, 0.48, "B5", 120), (2.0, 0.98, "E6", 124)],
        [(0.0, 0.96, "D6", 118), (1.0, 0.96, "C6", 114), (2.0, 0.96, "B5", 112)],
        [(0.0, 1.45, "C6", 116), (1.5, 0.48, "B5", 110), (2.0, 0.96, "A5", 108)],
        [(0.0, 1.95, "B5", 118), (2.5, 0.45, "D#5", 94)],  # pickup resolving cleanly to E4!
    ]
    for i, seq in enumerate(mel_c):
        add_mel(24 + i, seq, oct_double=-1)

    markers = [
        (0 * bpb, "Section A - Solemn Theme"),
        (8 * bpb, "Section A' - Surging Sweep"),
        (16 * bpb, "Section B - Neapolitan Climb"),
        (24 * bpb, "Section C - Grand Climax"),
    ]
    return ("Demo A - Starry Waltz (Em 3/4)", bpm, 3, 4, 32 * bpb, notes, pedals, markers)


# ===========================================================================
# DEMO B: 造物圣咏 · 庄严四拍史诗进行曲 (108 BPM, 4/4, D minor, 24 bars = 53.33s)
# Iconic head motif: D - F - A - Bb | A... G F | G - Bb - D - C | A...
# ===========================================================================
def build_demo_b() -> Tuple[str, float, int, int, float, List[Note], List[float], List[Tuple[float, str]]]:
    bpm = 108.0
    bpb = 4.0  # 4/4
    notes: List[Note] = []
    pedals: List[float] = []

    def add_mel(bar: int, seq: Sequence[Tuple[float, float, str, int]], oct_double: int = 0) -> None:
        base_q = bar * bpb
        for off, dur, pitch, vel in seq:
            p = _m(pitch)
            notes.append(Note(p, base_q + off, dur, vel, "melody"))
            if oct_double != 0:
                notes.append(Note(p + 12 * oct_double, base_q + off, dur, max(38, vel - 10), "melody"))

    def add_march_bar(bar: int, half1: Tuple[str, Sequence[str]], half2: Tuple[str, Sequence[str]] | None, style: str, vb: int, vc: int) -> None:
        q = bar * bpb
        pedals.append(q)
        if half2 is not None:
            pedals.append(q + 2.0)

        def emit_half(start_q: float, root: str, chord: Sequence[str], length: float) -> None:
            r = _m(root)
            cs = [_m(x) for x in chord]
            if style == "cathedral":
                notes.append(Note(r, start_q, length - 0.12, vb, "bass"))
                notes.append(Note(r + 12, start_q, length - 0.15, vb - 8, "bass"))
                for c in cs:
                    notes.append(Note(c, start_q, length - 0.25, vc, "harmony"))
            elif style == "procession":
                # Steady stately pulsing quarters like solemn brass + timpani
                steps = int(length)
                for s in range(steps):
                    acc = 8 if s == 0 else (-8 if s % 2 == 1 else 0)
                    notes.append(Note(r, start_q + s, 0.85, vb + acc, "bass"))
                    if s == 0:
                        notes.append(Note(r + 12, start_q, 1.8, vb - 6, "bass"))
                    for c in cs:
                        notes.append(Note(c, start_q + s, 0.68, vc + acc // 2, "harmony"))
            elif style == "drive":
                # Energetic dotted + 8th symphonic ostinato
                notes.append(Note(r, start_q, length - 0.1, vb + 4, "bass"))
                notes.append(Note(r + 12, start_q, 0.9, vb - 4, "bass"))
                steps = int(length * 2)
                for k in range(steps):
                    p = cs[k % len(cs)]
                    acc = 6 if k % 2 == 0 else -4
                    notes.append(Note(p, start_q + k * 0.5, 0.45, vc + acc, "harmony"))
            elif style == "monumental":
                # Full towering orchestral grand chords with heavy octave downbeats + breath
                lo = r - 12 if r >= 36 else r
                notes.append(Note(lo, start_q, length - 0.08, min(124, vb + 10), "bass"))
                notes.append(Note(r, start_q, length - 0.10, vb + 4, "bass"))
                for s in range(int(length)):
                    if s in (0, 2):
                        for c in cs:
                            notes.append(Note(c, start_q + s, 0.92, vc + 8, "harmony"))
                    else:
                        notes.append(Note(cs[0], start_q + s, 0.42, vc - 2, "harmony"))
                        notes.append(Note(cs[-1], start_q + s + 0.5, 0.42, vc + 2, "harmony"))
            elif style == "drop":
                # Dramatic grand sustain letting the resonant dominant ring before next bar
                notes.append(Note(r, start_q, 3.85, vb + 8, "bass"))
                notes.append(Note(r + 12, start_q, 3.6, vb, "bass"))
                for c in cs:
                    notes.append(Note(c, start_q, 2.8, vc + 6, "harmony"))

        if half2 is None:
            emit_half(q, half1[0], half1[1], 4.0)
        else:
            emit_half(q, half1[0], half1[1], 2.0)
            emit_half(q + 2.0, half2[0], half2[1], 2.0)

    # --- Section A (Bars 0-7): Stately Cathedral Proclamation ---
    add_march_bar(0, ("D2", ["A2", "D3", "F3"]), None, "cathedral", 80, 56)
    add_march_bar(1, ("Bb1", ["F2", "Bb2", "D3"]), None, "cathedral", 78, 56)
    add_march_bar(2, ("G2", ["D3", "G3", "Bb3"]), ("C2", ["G2", "C3", "E3"]), "cathedral", 78, 56)
    add_march_bar(3, ("A1", ["E2", "A2", "D3"]), ("A1", ["E2", "A2", "C#3"]), "cathedral", 80, 58)
    add_march_bar(4, ("D2", ["A2", "D3", "F3"]), ("C2", ["A2", "C3", "F3"]), "procession", 84, 60)
    add_march_bar(5, ("Bb1", ["F2", "Bb2", "D3"]), ("F2", ["A2", "C3", "F3"]), "procession", 88, 64)
    add_march_bar(6, ("G2", ["Bb2", "D3", "G3"]), ("Eb2", ["G2", "Bb2", "Eb3"]), "procession", 86, 62)  # Neapolitan bII!
    add_march_bar(7, ("A1", ["E2", "A2", "C#3"]), None, "drop", 88, 64)

    mel_a = [
        [(0.0, 1.45, "D4", 88), (1.5, 0.48, "F4", 82), (2.0, 0.96, "A4", 94), (3.0, 0.96, "Bb4", 98)],
        [(0.0, 2.40, "A4", 94), (2.5, 0.48, "G4", 84), (3.0, 0.96, "F4", 86)],
        [(0.0, 1.45, "G4", 88), (1.5, 0.48, "Bb4", 92), (2.0, 0.96, "D5", 98), (3.0, 0.96, "C5", 90)],
        [(0.0, 1.95, "A4", 92), (2.0, 1.40, "E4", 80)],
        [(0.0, 1.45, "D5", 98), (1.5, 0.48, "C5", 92), (2.0, 0.96, "Bb4", 96), (3.0, 0.96, "A4", 94)],
        [(0.0, 1.95, "F5", 108), (2.0, 0.96, "E5", 100), (3.0, 0.96, "D5", 98)],  # Giant minor-6th whale cry!
        [(0.0, 0.96, "D5", 98), (1.0, 0.96, "Bb4", 92), (2.0, 1.45, "G4", 94), (3.5, 0.48, "Bb4", 92)],
        [(0.0, 2.20, "A4", 100)],  # Spacious silence!
    ]
    for i, seq in enumerate(mel_a):
        add_mel(i, seq, oct_double=0)

    # --- Section B (Bars 8-15): Chromatic Rising Battle Tension ---
    add_march_bar(8, ("Bb1", ["F2", "Bb2", "D3", "F3"]), None, "drive", 90, 66)
    add_march_bar(9, ("C2", ["G2", "C3", "E3", "G3"]), None, "drive", 92, 68)
    add_march_bar(10, ("D2", ["A2", "D3", "F3", "A3"]), ("F2", ["A2", "C3", "F3"]), "drive", 94, 70)
    add_march_bar(11, ("E2", ["G#2", "B2", "E3"]), None, "procession", 96, 72)   # Fierce chromatic mediant!
    add_march_bar(12, ("G2", ["Bb2", "D3", "G3"]), None, "drive", 98, 74)
    add_march_bar(13, ("Eb2", ["G2", "Bb2", "Eb3"]), None, "drive", 102, 78)     # Grand Neapolitan surge!
    add_march_bar(14, ("C#2", ["G2", "Bb2", "E3"]), ("A1", ["G2", "C#3", "E3"]), "procession", 104, 80)
    add_march_bar(15, ("A1", ["E2", "A2", "C#3", "G3"]), None, "drop", 108, 84)

    mel_b = [
        [(0.0, 1.45, "F4", 96), (1.5, 0.48, "A4", 94), (2.0, 1.95, "D5", 104)],
        [(0.0, 1.45, "G4", 98), (1.5, 0.48, "C5", 102), (2.0, 1.95, "E5", 108)],
        [(0.0, 0.96, "F5", 110), (1.0, 0.96, "E5", 104), (2.0, 0.96, "D5", 102), (3.0, 0.96, "C5", 100)],
        [(0.0, 1.95, "B4", 106), (2.0, 1.45, "G#4", 98)],
        [(0.0, 1.45, "Bb4", 104), (1.5, 0.48, "D5", 108), (2.0, 1.95, "G5", 114)],
        [(0.0, 1.45, "Eb5", 112), (1.5, 0.48, "G5", 116), (2.0, 1.95, "Bb5", 120)],
        [(0.0, 1.45, "A5", 116), (1.5, 0.48, "G5", 112), (2.0, 0.96, "F5", 110), (3.0, 0.96, "E5", 112)],
        [(0.0, 2.25, "A5", 120)],  # Grand breath before monumental return!
    ]
    for i, seq in enumerate(mel_b):
        add_mel(8 + i, seq, oct_double=-1 if i >= 4 else 0)

    # --- Section C (Bars 16-23): Monumental Sovereign Climax ---
    add_march_bar(16, ("D2", ["A2", "D3", "F3", "A3"]), None, "monumental", 108, 84)
    add_march_bar(17, ("Bb1", ["F2", "Bb2", "D3", "F3"]), None, "monumental", 108, 84)
    add_march_bar(18, ("G2", ["D3", "G3", "Bb3"]), ("C2", ["G2", "C3", "E3"]), "monumental", 108, 84)
    add_march_bar(19, ("A1", ["E2", "A2", "D3"]), ("A1", ["E2", "A2", "C#3"]), "monumental", 110, 86)
    add_march_bar(20, ("D2", ["A2", "D3", "F3"]), ("C2", ["A2", "C3", "F3"]), "monumental", 112, 88)
    add_march_bar(21, ("Bb1", ["F2", "Bb2", "D3"]), ("F2", ["A2", "C3", "F3"]), "monumental", 114, 90)
    add_march_bar(22, ("G2", ["Bb2", "D3", "G3"]), ("Eb2", ["G2", "Bb2", "Eb3"]), "monumental", 112, 88)
    add_march_bar(23, ("A1", ["E2", "A2", "C#3"]), None, "drop", 114, 88)

    mel_c = [
        [(0.0, 1.45, "D5", 116), (1.5, 0.48, "F5", 112), (2.0, 0.96, "A5", 120), (3.0, 0.96, "Bb5", 124)],
        [(0.0, 2.40, "A5", 120), (2.5, 0.48, "G5", 112), (3.0, 0.96, "F5", 114)],
        [(0.0, 1.45, "G5", 116), (1.5, 0.48, "Bb5", 118), (2.0, 0.96, "D6", 124), (3.0, 0.96, "C6", 116)],
        [(0.0, 1.95, "A5", 118), (2.0, 1.25, "E5", 108), (3.5, 0.46, "A5", 112)],
        [(0.0, 1.45, "D6", 122), (1.5, 0.48, "C6", 116), (2.0, 0.96, "Bb5", 118), (3.0, 0.96, "A5", 116)],
        [(0.0, 1.95, "F6", 126), (2.0, 0.96, "E6", 120), (3.0, 0.96, "D6", 118)],
        [(0.0, 0.96, "D6", 118), (1.0, 0.96, "Bb5", 114), (2.0, 1.45, "G5", 114), (3.5, 0.48, "Bb5", 112)],
        [(0.0, 2.20, "A5", 120), (3.0, 0.92, "C#5", 98)],  # resolves back to D4!
    ]
    for i, seq in enumerate(mel_c):
        add_mel(16 + i, seq, oct_double=-1)

    markers = [
        (0 * bpb, "Section A - Cathedral Theme"),
        (8 * bpb, "Section B - Chromatic Ascent"),
        (16 * bpb, "Section C - Sovereign Climax"),
    ]
    return ("Demo B - Cathedral March (Dm 4/4)", bpm, 4, 4, 24 * bpb, notes, pedals, markers)


# ===========================================================================
# DEMO C: 万象潮汐 · 恢弘 6/8 史诗涌浪 (quarter=126 / dotted-quarter=84, 6/8, F# minor, 32 bars = 45.71s)
# Iconic head motif: F# - C# - D | C# - A - B | C# B A G# | G#...
# ===========================================================================
def build_demo_c() -> Tuple[str, float, int, int, float, List[Note], List[float], List[Tuple[float, str]]]:
    bpm_quarter = 126.0  # in 6/8, 1 bar = 6 eighths = 3.0 quarter-note beats -> dotted-q = 84 BPM!
    bpb = 3.0
    e = 0.5  # one 8th note = 0.5 quarter-note beats
    notes: List[Note] = []
    pedals: List[float] = []

    def add_mel(bar: int, seq: Sequence[Tuple[float, float, str, int]], oct_double: int = 0) -> None:
        base_q = bar * bpb
        for off_e, dur_e, pitch, vel in seq:
            p = _m(pitch)
            notes.append(Note(p, base_q + off_e * e, dur_e * e, vel, "melody"))
            if oct_double != 0:
                notes.append(Note(p + 12 * oct_double, base_q + off_e * e, dur_e * e, max(38, vel - 12), "melody"))

    def add_tide_bar(bar: int, root: str, arp_pitches: Sequence[str], style: str, vb: int, vc: int) -> None:
        q = bar * bpb
        pedals.append(q)
        r = _m(root)
        ap = [_m(x) for x in arp_pitches]
        if style == "calm":
            notes.append(Note(r, q, 2.85, vb, "bass"))
            for k in range(6):
                acc = 6 if k in (0, 3) else -4
                notes.append(Note(ap[k % len(ap)], q + k * e, 0.65, vc + acc, "harmony"))
        elif style == "swell":
            notes.append(Note(r, q, 2.85, vb + 4, "bass"))
            notes.append(Note(r + 12, q + 3 * e, 1.35, vb - 6, "bass"))
            for k in range(6):
                acc = 8 if k in (0, 3) else (-2 if k in (1, 4) else 2)
                notes.append(Note(ap[k % len(ap)], q + k * e, 0.72, vc + acc, "harmony"))
        elif style == "gallop":
            # Two strong dotted-quarter tidal surges per bar
            for beat_e in (0, 3):
                notes.append(Note(r, q + beat_e * e, 1.35, vb + (6 if beat_e == 0 else 0), "bass"))
                notes.append(Note(r + 12, q + beat_e * e, 0.9, vb - 6, "bass"))
                for c in ap[:3]:
                    notes.append(Note(c, q + (beat_e + 1) * e, 0.42, vc, "harmony"))
                    notes.append(Note(c, q + (beat_e + 2) * e, 0.45, vc + 4, "harmony"))
        elif style == "breach":
            # Full roaring ocean octave surge
            lo = r - 12 if r >= 36 else r
            notes.append(Note(lo, q, 2.9, min(124, vb + 10), "bass"))
            notes.append(Note(r, q, 2.9, vb + 4, "bass"))
            notes.append(Note(r, q + 3 * e, 1.4, vb, "bass"))
            for k in range(6):
                acc = 10 if k in (0, 3) else 0
                notes.append(Note(ap[k % len(ap)], q + k * e, 0.68, vc + acc, "harmony"))
                if k in (0, 3):
                    notes.append(Note(ap[2], q + k * e, 0.85, vc + 4, "harmony"))
        elif style == "crest":
            notes.append(Note(r, q, 2.85, vb + 6, "bass"))
            notes.append(Note(r + 12, q, 2.65, vb, "bass"))
            for c in ap[:3]:
                notes.append(Note(c, q, 2.4, vc + 4, "harmony"))

    prog_a = [
        ("F#2", ["F#2", "C#3", "F#3", "A3", "F#3", "C#3"]),
        ("D2",  ["D2",  "A2",  "D3",  "F#3", "A3", "F#3"]),
        ("B1",  ["B1",  "F#2", "B2",  "D3",  "F#3", "D3"]),
        ("C#2", ["C#2", "G#2", "C#3", "E#3", "G#3", "E#3"]),
        ("F#2", ["F#2", "C#3", "F#3", "A3", "C#4", "A3"]),
        ("D2",  ["D2",  "A2",  "D3",  "F#3", "A3", "F#3"]),
        ("E2",  ["E2",  "B2",  "E3",  "G#3", "B3", "G#3"]),
        ("C#2", ["C#2", "G#2", "C#3", "E#3", "G#3", "C#3"]),
    ]

    mel_a = [
        [(0, 2.9, "F#4", 86), (3, 1.9, "C#5", 94), (5, 0.95, "D5", 98)],
        [(0, 2.9, "C#5", 92), (3, 1.9, "A4", 84),  (5, 0.95, "B4", 86)],
        [(0, 1.9, "C#5", 90), (2, 0.95, "B4", 84), (3, 1.9, "A4", 84), (5, 0.95, "G#4", 82)],
        [(0, 3.6, "G#4", 86)],
        [(0, 1.9, "F#4", 88), (2, 0.95, "A4", 90), (3, 1.9, "C#5", 98), (5, 0.95, "F#5", 106)],
        [(0, 1.9, "E5", 100), (2, 0.95, "D5", 94), (3, 1.9, "C#5", 92), (5, 0.95, "B4", 88)],
        [(0, 1.9, "A4", 90),  (2, 0.95, "B4", 92), (3, 1.9, "D5", 98),  (5, 0.95, "C#5", 94)],
        [(0, 3.8, "C#5", 96)],
    ]

    # Section A (Bars 0-7): Flowing calm oceanic horizon
    for i, (r, ap) in enumerate(prog_a):
        add_tide_bar(i, r, ap, "crest" if i == 7 else "calm", 76, 54)
        add_mel(i, mel_a[i])

    # Section A' (Bars 8-15): Deepening tide & soaring answer
    for i, (r, ap) in enumerate(prog_a):
        add_tide_bar(8 + i, r, ap, "swell", 88, 66)
    mel_ap = list(mel_a)
    mel_ap[3] = [(0, 2.9, "G#4", 94), (3, 0.95, "A4", 90), (4, 0.95, "B4", 94), (5, 0.95, "C#5", 98)]
    mel_ap[5] = [(0, 1.9, "A5", 112), (2, 0.95, "G#5", 106), (3, 1.9, "F#5", 104), (5, 0.95, "E5", 100)]
    mel_ap[6] = [(0, 1.9, "D5", 102), (2, 0.95, "E5", 104), (3, 1.9, "F#5", 108), (5, 0.95, "E5", 102)]
    mel_ap[7] = [(0, 3.8, "E#5", 106), (5, 0.95, "F#5", 98)]
    for i in range(8):
        add_mel(8 + i, [(o, d, p, min(116, v + 10)) for o, d, p, v in mel_ap[i]], oct_double=1 if i in (4, 5) else 0)

    # Section B (Bars 16-23): Radiant A maj -> Cosmic Neapolitan G maj -> Dorian B -> C#7!
    prog_b = [
        ("A2",  ["A2",  "E3",  "A3",  "C#4", "A3",  "E3"]),
        ("G#2", ["G#2", "B2",  "E3",  "G#3", "E3",  "B2"]),
        ("F#2", ["F#2", "C#3", "F#3", "A3",  "F#3", "C#3"]),
        ("D2",  ["D2",  "A2",  "D3",  "F#3", "A3",  "F#3"]),
        ("G2",  ["G2",  "B2",  "D3",  "G3",  "D3",  "B2"]),     # Radiant Neapolitan bII!
        ("B1",  ["B1",  "F#2", "B2",  "D#3", "F#3", "D#3"]),    # Noble Dorian IV major lift!
        ("D2",  ["D2",  "G#2", "B2",  "E#3", "B2",  "G#2"]),    # Fierce tritone tension!
        ("C#2", ["C#2", "G#2", "C#3", "E#3", "G#3", "C#3"]),
    ]
    for i, (r, ap) in enumerate(prog_b):
        st = "crest" if i == 7 else ("gallop" if i in (4, 5, 6) else "swell")
        add_tide_bar(16 + i, r, ap, st, 94 + i * 2, 72 + i * 2)

    mel_b = [
        [(0, 2.9, "E5", 104), (3, 1.9, "C#5", 98), (5, 0.95, "A4", 96)],
        [(0, 2.9, "B4", 100), (3, 2.8, "E5", 106)],
        [(0, 2.9, "F#5", 110), (3, 1.9, "E5", 104), (5, 0.95, "C#5", 100)],
        [(0, 2.9, "D5", 106), (3, 2.8, "F#5", 112)],
        [(0, 2.9, "G5", 116), (3, 1.9, "D5", 108), (5, 0.95, "G5", 116)],   # Neapolitan blaze!
        [(0, 2.9, "F#5", 114), (3, 1.9, "D#5", 110), (5, 0.95, "F#5", 114)],
        [(0, 1.9, "G#5", 116), (2, 0.95, "A5", 118), (3, 2.8, "B5", 122)],
        [(0, 3.8, "C#6", 124)],  # Dramatic intake before climax!
    ]
    for i, seq in enumerate(mel_b):
        add_mel(16 + i, seq, oct_double=-1 if i >= 4 else 0)

    # Section C (Bars 24-31): Breaching Leviathan Climax
    for i, (r, ap) in enumerate(prog_a):
        add_tide_bar(24 + i, r, ap, "crest" if i == 7 else "breach", 108, 84)
    mel_c = [
        [(0, 2.9, "F#5", 116), (3, 1.9, "C#6", 122), (5, 0.95, "D6", 124)],
        [(0, 2.9, "C#6", 120), (3, 1.9, "A5", 114),  (5, 0.95, "B5", 116)],
        [(0, 1.9, "C#6", 118), (2, 0.95, "B5", 112), (3, 1.9, "A5", 112), (5, 0.95, "G#5", 110)],
        [(0, 3.6, "G#5", 114), (4, 0.95, "A5", 108), (5, 0.95, "B5", 112)],
        [(0, 1.9, "F#5", 118), (2, 0.95, "A5", 118), (3, 1.9, "C#6", 122), (5, 0.95, "F#6", 126)],
        [(0, 1.9, "E6", 122),  (2, 0.95, "D6", 118), (3, 1.9, "C#6", 116), (5, 0.95, "B5", 112)],
        [(0, 1.9, "A5", 114),  (2, 0.95, "B5", 116), (3, 1.9, "D6", 120),  (5, 0.95, "C#6", 116)],
        [(0, 3.6, "C#6", 120), (5, 0.92, "E#5", 96)],  # pickup resolving to F#4!
    ]
    for i, seq in enumerate(mel_c):
        add_mel(24 + i, seq, oct_double=-1)

    markers = [
        (0 * bpb, "Section A - Horizon Tide"),
        (8 * bpb, "Section A' - Rising Swell"),
        (16 * bpb, "Section B - Radiant Shift"),
        (24 * bpb, "Section C - Breaching Climax"),
    ]
    return ("Demo C - Prism Tide (F#m 6/8)", bpm_quarter, 6, 8, 32 * bpb, notes, pedals, markers)


def main() -> int:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    piano = DryGrandPiano(SR)

    specs = [
        ("demo_A_starry_waltz_132bpm_3-4_Em", build_demo_a),
        ("demo_B_cathedral_march_108bpm_4-4_Dm", build_demo_b),
        ("demo_C_prism_tide_126bpm_6-8_Fsm", build_demo_c),
    ]
    for slug, builder in specs:
        title, bpm_q, ts_n, ts_d, total_q, notes, pedals, markers = builder()
        wav_path = OUT_DIR / f"{slug}.wav"
        mid_path = OUT_DIR / f"{slug}.mid"

        pcm = piano.render(notes, bpm_q, total_q, pedal_bars=pedals)
        write_wav_24bit(wav_path, pcm, SR)
        write_midi(mid_path, title, bpm_q, ts_n, ts_d, notes, markers)

        dur = len(pcm) / SR
        rms_db = 20.0 * math.log10(float(np.sqrt(np.mean(pcm ** 2))) + 1e-12)
        pk_db = 20.0 * math.log10(float(np.max(np.abs(pcm))) + 1e-12)
        print(f"OK {slug}: dur={dur:.3f}s | notes={len(notes):3d} | rms={rms_db:.1f} dBFS | peak={pk_db:.1f} dBFS | crest={pk_db - rms_db:.1f} dB")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
