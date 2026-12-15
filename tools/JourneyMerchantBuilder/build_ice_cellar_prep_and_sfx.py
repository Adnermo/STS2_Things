from __future__ import annotations

import math
import struct
import wave
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(r"d:\Things\Things-Workspace\STS2_Things")
VANILLA_ROOT = Path(r"d:\Things\Things-Workspace\STS2-V111")
SRC_DIR = ROOT / "source_assets" / "merchant" / "rail_ice_cellar"
REF_DIR = SRC_DIR / "refs"
SFX_DIR = ROOT / "sfx" / "journey"

SR = 44100


def build_ref_boards():
    REF_DIR.mkdir(parents=True, exist_ok=True)

    # 1. Room ref board (zero text!): Top = vanilla merchant room bg (exact layout & matte gouache density),
    #    Bottom-left = vintage railway carriage woodwork, Bottom-right = snow-forest glacial ice & brass palette
    atlas = Image.open(VANILLA_ROOT / "animations/backgrounds/merchant_room/bottom/shop_merchant_bottom.png").convert("RGB")
    v_bg = atlas.crop((3, 2122, 5123, 4522)).resize((1280, 600), Image.Resampling.LANCZOS)

    train_int = Image.open(ROOT / "images/rooms/journey_train/journey_train_intact_interior.png").convert("RGB")
    train_int = train_int.resize((636, 320), Image.Resampling.LANCZOS)

    snow_vista = Image.open(ROOT / "images/rooms/journey_train/journey_train_snow_forest_epic_vista.png").convert("RGBA")
    snow_bg = Image.new("RGB", snow_vista.size, (20, 32, 46))
    snow_bg.paste(snow_vista, (0, 0), snow_vista)
    # Crop vivid glacier-ice & brass clockwork mountain segment
    sw, sh = snow_bg.size
    snow_crop = snow_bg.crop((int(sw * 0.25), 0, int(sw * 0.78), sh)).resize((636, 320), Image.Resampling.LANCZOS)

    board = Image.new("RGB", (1280, 928), (12, 16, 22))
    board.paste(v_bg, (0, 0))
    board.paste(train_int, (0, 608))
    board.paste(snow_crop, (644, 608))
    board.save(REF_DIR / "ice_cellar_room_ref.png", optimize=True)

    # 2. Rug ref board (zero text!): vanilla shop_rug.png on clean bright green chroma or neutral slate
    #    so exact ragged border silhouette, bottom-left curled corner, right-half stitch rhythm & right stub tag are clear!
    rug = Image.open(VANILLA_ROOT / "images/rooms/merchant_room/shop_rug.png").convert("RGBA")
    rug_board = Image.new("RGB", rug.size, (32, 36, 44))
    rug_board.paste(rug, (0, 0), rug)
    rug_board.resize((1280, 824), Image.Resampling.LANCZOS).save(REF_DIR / "ice_cellar_rug_ref.png", optimize=True)

    # 3. Pure 100% first-hand vanilla STS2 lineless matte-gouache style lock board (ZERO text!)
    skill_res = Path(r"C:\Users\adner\.gemini\config\skills\sts2-background-art\resources")
    v_bg2 = atlas.crop((3, 2122, 5123, 4522)).resize((960, 450), Image.Resampling.LANCZOS)
    swatch = Image.open(skill_res / "swatch_bg_1to1_brushwork.png").convert("RGB").resize((960, 450), Image.Resampling.LANCZOS)
    under = Image.open(skill_res / "ref_assembled_underdocks_v1.png").convert("RGB").resize((960, 450), Image.Resampling.LANCZOS)
    rug_v = rug_board.resize((960, 450), Image.Resampling.LANCZOS)
    v_board = Image.new("RGB", (1936, 916), (12, 14, 18))
    v_board.paste(v_bg2, (4, 4))
    v_board.paste(swatch, (972, 4))
    v_board.paste(under, (4, 462))
    v_board.paste(rug_v, (972, 462))
    v_board.save(REF_DIR / "vanilla_sts2_lineless_ref.png", optimize=True)

    print("Saved zero-text ref boards:")
    print(f"  {REF_DIR / 'ice_cellar_room_ref.png'}")
    print(f"  {REF_DIR / 'ice_cellar_rug_ref.png'}")
    print(f"  {REF_DIR / 'vanilla_sts2_lineless_ref.png'}")


def bandpass(x: np.ndarray, f_lo: float, f_hi: float) -> np.ndarray:
    n = len(x)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    spec = np.fft.rfft(x)
    lo_mask = 1.0 / (1.0 + (f_lo / np.maximum(freqs, 1e-3)) ** 4)
    hi_mask = 1.0 / (1.0 + (freqs / max(f_hi, 1.0)) ** 4)
    return np.fft.irfft(spec * lo_mask * hi_mask, n=n)


def write_wav_and_import(path: Path, left: np.ndarray, right: np.ndarray, loop: bool = False):
    path.parent.mkdir(parents=True, exist_ok=True)
    peak = max(float(np.max(np.abs(left))), float(np.max(np.abs(right))), 1e-6)
    target_peak = 0.28 if loop else 0.72
    gain = min(1.0, target_peak / peak) if peak > target_peak else (target_peak / peak)
    l16 = np.clip(left * gain * 32767.0, -32767, 32767).astype(np.int16)
    r16 = np.clip(right * gain * 32767.0, -32767, 32767).astype(np.int16)
    interleaved = np.empty(len(l16) * 2, dtype=np.int16)
    interleaved[0::2] = l16
    interleaved[1::2] = r16

    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(interleaved.tobytes())

    rel = path.relative_to(ROOT).as_posix()
    loop_mode = 2 if loop else 0
    loop_end = -1
    imp_path = Path(str(path) + ".import")
    imp_path.write_text(
        f"""[remap]

importer="wav"
type="AudioStreamWAV"

[deps]

source_file="res://{rel}"

[params]

force/8_bit=false
force/mono=false
force/max_rate=false
force/max_rate_hz=44100
edit/trim=false
edit/normalize=false
edit/loop_mode={loop_mode}
edit/loop_begin=0
edit/loop_end={loop_end}
compress/mode=2
""",
        encoding="utf-8",
    )
    peak_db = 20.0 * math.log10(max(float(np.max(np.abs(l16))) / 32767.0, 1e-6))
    print(f"  {path.name:30s} {len(l16)/SR:5.2f}s  peak={peak_db:5.1f} dBFS  loop={loop}  QOA")


def synth_rug_open(seed: int, pitch_mul: float) -> tuple[np.ndarray, np.ndarray]:
    rng = np.random.default_rng(seed)
    dur = 0.68
    n = int(SR * dur)
    t = np.arange(n, dtype=np.float64) / SR

    # 1. Heavy frost-stiffened wool unfurling swoosh (0.00 -> 0.42s)
    env_cloth = np.exp(-((t - 0.14) / 0.11) ** 2) * (1.0 - np.exp(-t / 0.025))
    noise_l = rng.standard_normal(n)
    noise_r = rng.standard_normal(n)
    cloth_l = bandpass(noise_l, 220, 1650) * env_cloth * 0.55
    cloth_r = bandpass(noise_r, 240, 1780) * env_cloth * 0.55

    # 2. Delicate crystalline frost-rime crackle ticks (0.04 -> 0.34s)
    crackle_l = np.zeros(n)
    crackle_r = np.zeros(n)
    for k in range(14):
        t0 = 0.03 + k * 0.022 + rng.uniform(-0.006, 0.006)
        idx = int(t0 * SR)
        if idx >= n - 800:
            continue
        seg_t = np.arange(800) / SR
        f0 = rng.uniform(2600, 6200) * pitch_mul
        burst = np.sin(2 * np.pi * f0 * seg_t) * np.exp(-seg_t / rng.uniform(0.006, 0.018))
        pan = rng.uniform(0.2, 0.8)
        amp = rng.uniform(0.05, 0.14) * (1.0 - k / 18.0)
        crackle_l[idx : idx + 800] += burst * amp * (1.0 - pan)
        crackle_r[idx : idx + 800] += burst * amp * pan

    # 3. Gentle icy glass celesta shimmer triad (D5, F#5, A5, C#6 -> cool crystalline chord!)
    chime_l = np.zeros(n)
    chime_r = np.zeros(n)
    notes = [(0.11, 1174.66, 0.35), (0.16, 1479.98, 0.65), (0.22, 1760.00, 0.42), (0.28, 2217.46, 0.60)]
    for t0, freq, pan in notes:
        mask = t >= t0
        dt = t[mask] - t0
        f = freq * pitch_mul
        sig = (
            0.70 * np.sin(2 * np.pi * f * dt) * np.exp(-dt / 0.18)
            + 0.25 * np.sin(2 * np.pi * f * 2.756 * dt) * np.exp(-dt / 0.055)
        ) * (1.0 - np.exp(-dt / 0.004))
        chime_l[mask] += sig * 0.20 * (1.0 - pan * 0.6)
        chime_r[mask] += sig * 0.20 * (0.4 + pan * 0.6)

    # 4. Soft cold wooden floor settle thump at 0.26s
    thump_mask = t >= 0.24
    dt_th = t[thump_mask] - 0.24
    thump = np.sin(2 * np.pi * (92.0 * np.exp(-dt_th * 6.0) + 48.0) * dt_th) * np.exp(-dt_th / 0.048) * 0.32
    cloth_l[thump_mask] += thump
    cloth_r[thump_mask] += thump

    fade_out = np.clip((dur - t) / 0.06, 0.0, 1.0)
    return (cloth_l + crackle_l + chime_l) * fade_out, (cloth_r + crackle_r + chime_r) * fade_out


def synth_rug_close(seed: int, pitch_mul: float) -> tuple[np.ndarray, np.ndarray]:
    rng = np.random.default_rng(seed)
    dur = 0.42
    n = int(SR * dur)
    t = np.arange(n, dtype=np.float64) / SR

    # Soft muffled heavy wool roll-up + muted cold brass tap
    env = np.exp(-((t - 0.11) / 0.085) ** 2) * (1.0 - np.exp(-t / 0.015))
    cloth_l = bandpass(rng.standard_normal(n), 180, 1250) * env * 0.50
    cloth_r = bandpass(rng.standard_normal(n), 195, 1340) * env * 0.50

    # Gentle descending frost chime (A5 -> E5)
    chime_l = np.zeros(n)
    chime_r = np.zeros(n)
    for t0, freq, pan in [(0.05, 1760.0, 0.6), (0.12, 1318.5, 0.4)]:
        mask = t >= t0
        dt = t[mask] - t0
        f = freq * pitch_mul
        sig = np.sin(2 * np.pi * f * dt) * np.exp(-dt / 0.095) * (1.0 - np.exp(-dt / 0.004))
        chime_l[mask] += sig * 0.13 * (1.0 - pan * 0.5)
        chime_r[mask] += sig * 0.13 * (0.5 + pan * 0.5)

    # Muted wooden fold thud at 0.17s
    m = t >= 0.16
    dt_m = t[m] - 0.16
    thud = np.sin(2 * np.pi * (86.0 * np.exp(-dt_m * 7.0) + 44.0) * dt_m) * np.exp(-dt_m / 0.040) * 0.34
    cloth_l[m] += thud
    cloth_r[m] += thud

    fade = np.clip((dur - t) / 0.05, 0.0, 1.0)
    return (cloth_l + chime_l) * fade, (cloth_r + chime_r) * fade


def synth_ice_ambience(seed: int) -> tuple[np.ndarray, np.ndarray]:
    # 10.0s seamless circularly-periodic sub-zero cold-vault air draft + faint crystalline ice-settle pings
    rng = np.random.default_rng(seed)
    dur = 10.0
    n = int(SR * dur)
    t = np.arange(n, dtype=np.float64) / SR

    # Strictly periodic FFT-filtered cold vault breath (zero loop click!)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    def periodic_band(f_lo: float, f_hi: float, slope: float = 2.0) -> np.ndarray:
        raw = rng.standard_normal(n)
        spec = np.fft.rfft(raw)
        mask = (1.0 / (1.0 + (f_lo / np.maximum(freqs, 1e-3)) ** 4)) * (1.0 / (1.0 + (freqs / f_hi) ** 4))
        mask *= 1.0 / np.maximum(freqs / f_lo, 1.0) ** (slope * 0.25)
        return np.fft.irfft(spec * mask, n=n)

    # Slow airy cryo-draft modulation (strictly integer cycles over 10.0s!)
    mod_l = 0.72 + 0.18 * np.sin(2 * np.pi * 1.0 * t / dur) + 0.10 * np.cos(2 * np.pi * 2.0 * t / dur + 0.7)
    mod_r = 0.72 + 0.18 * np.sin(2 * np.pi * 1.0 * t / dur + 1.1) + 0.10 * np.cos(2 * np.pi * 3.0 * t / dur - 0.5)

    low_l = periodic_band(55, 220) * mod_l * 0.38
    low_r = periodic_band(58, 228) * mod_r * 0.38
    air_l = periodic_band(340, 1450) * (0.65 + 0.35 * np.sin(2 * np.pi * 2.0 * t / dur)) * 0.22
    air_r = periodic_band(360, 1520) * (0.65 + 0.35 * np.sin(2 * np.pi * 2.0 * t / dur + 0.9)) * 0.22

    # 3 super-delicate distant ice-crystal stress pings wrapped circularly
    pings_l = np.zeros(n)
    pings_r = np.zeros(n)
    for t0, f0, pan in [(1.8, 2940.0, 0.25), (5.4, 3520.0, 0.78), (8.2, 2480.0, 0.42)]:
        seg_len = int(0.45 * SR)
        st = np.arange(seg_len) / SR
        ping = (
            np.sin(2 * np.pi * f0 * st) * np.exp(-st / 0.11)
            + 0.35 * np.sin(2 * np.pi * f0 * 1.498 * st) * np.exp(-st / 0.05)
        ) * (1.0 - np.exp(-st / 0.003)) * 0.055
        idx = (int(t0 * SR) + np.arange(seg_len)) % n
        pings_l[idx] += ping * (1.0 - pan * 0.65)
        pings_r[idx] += ping * (0.35 + pan * 0.65)

    return low_l + air_l + pings_l, low_r + air_r + pings_r


def synth_ice_break(seed: int, pitch_mul: float) -> tuple[np.ndarray, np.ndarray]:
    rng = np.random.default_rng(seed)
    dur = 0.56
    n = int(SR * dur)
    t = np.arange(n, dtype=np.float64) / SR

    # Sharp brittle ice-cube crack transient (0.00..0.06s)
    crack_env = np.exp(-t / 0.016) * (1.0 - np.exp(-t / 0.0015))
    l = bandpass(rng.standard_normal(n), 1400, 9500) * crack_env * 0.72
    r = bandpass(rng.standard_normal(n), 1500, 9800) * crack_env * 0.72

    # Crisp hollow ice-block snap
    snap = np.sin(2 * np.pi * (420.0 * np.exp(-t * 18.0) + 160.0) * t) * np.exp(-t / 0.022) * 0.34
    l += snap
    r += snap

    # 18 tumbling crystalline ice shards sparkling outward
    for k in range(18):
        t0 = 0.008 + (k**1.25) * 0.0085 + rng.uniform(0.0, 0.014)
        idx = int(t0 * SR)
        if idx >= n - 2400:
            continue
        st = np.arange(2400) / SR
        f0 = rng.uniform(2200, 7400) * pitch_mul
        ping = (
            0.70 * np.sin(2 * np.pi * f0 * st)
            + 0.30 * np.sin(2 * np.pi * f0 * 2.41 * st)
        ) * np.exp(-st / rng.uniform(0.012, 0.045)) * (1.0 - np.exp(-st / 0.001))
        pan = rng.uniform(0.12, 0.88)
        amp = rng.uniform(0.06, 0.19) * (1.0 - k / 24.0)
        l[idx : idx + 2400] += ping * amp * (1.0 - pan * 0.7)
        r[idx : idx + 2400] += ping * amp * (0.3 + pan * 0.7)

    fade = np.clip((dur - t) / 0.06, 0.0, 1.0)
    return l * fade, r * fade


def main():
    build_ref_boards()
    print("Synthesizing Ice Cellar SFX:")
    for idx, (seed, pm) in enumerate([(8101, 1.00), (8102, 1.045)], start=1):
        l, r = synth_rug_open(seed, pm)
        write_wav_and_import(SFX_DIR / f"ice_cellar_rug_open-0{idx}.wav", l, r, loop=False)
    for idx, (seed, pm) in enumerate([(8201, 1.00), (8202, 0.96)], start=1):
        l, r = synth_rug_close(seed, pm)
        write_wav_and_import(SFX_DIR / f"ice_cellar_rug_close-0{idx}.wav", l, r, loop=False)
    for idx, (seed, pm) in enumerate([(8401, 1.00), (8402, 1.07)], start=1):
        l, r = synth_ice_break(seed, pm)
        write_wav_and_import(SFX_DIR / f"ice_cellar_ice_break-0{idx}.wav", l, r, loop=False)
    al, ar = synth_ice_ambience(8301)
    write_wav_and_import(SFX_DIR / "ice_cellar_ambience.wav", al, ar, loop=True)


if __name__ == "__main__":
    main()
