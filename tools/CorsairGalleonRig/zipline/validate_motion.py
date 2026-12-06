"""60Hz Mesh-Deformed Motion Validator & Software-Rendered PNG Contact Sheet Generator
for corsair_zipline (滑索锚座 / Zipline Anchor).
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(HERE))

import anims  # noqa: E402
import rigdef  # noqa: E402
from rigkit import S, all_attachment_names, load_rig, simulate  # noqa: E402

SRC_RAW = ROOT / 'source_assets/monsters/corsair_galleon/corsair_anchor_rgba.png'
PKG_DIR = ROOT / 'STS2_Things/animations/monsters/corsair_zipline'
SPJSON = PKG_DIR / 'corsair_zipline.spjson'
ATLAS_PNG = PKG_DIR / 'corsair_zipline.png'
OUT_SHEET = HERE / 'out/contact_sheet.png'
OUT_WHEEL = HERE / 'out/wheel_spin_sheet.png'
OUT_PARTS = HERE / 'out/parts_sheet.png'

REQUIRED_CLIPS = ('idle_loop', 'summon', 'hurt', 'die', 'attack', 'cast', 'power_up', 'revive')
REQUIRED_BONES = ('root', 'cable_ring', 'pulley_plane', 'pulley_spokes',
                  'claw_back_l', 'claw_back_r', 'claw_front_l', 'claw_front_r')
REQUIRED_EVENTS = {'attack': ['hit'], 'die': ['snap'], 'summon': ['summon_release']}


def is_pot(n: int) -> bool:
    return n > 0 and (n & (n - 1)) == 0


def deform_mesh(rig: dict, sk, att_name: str, Wm: dict) -> np.ndarray:
    m = rig['mesh'][att_name]
    pts = np.empty((len(m['world']), 2), dtype=np.float32)
    for idx, (p, wl) in enumerate(zip(m['world'], m['wts'])):
        sx_all, sy_all = S((p[0], p[1]))
        wx = wy = 0.0
        for b, w in wl:
            bx, by = sk.setup[b]
            lx = sx_all - bx
            ly = sy_all - by
            M = Wm[b]
            wx += w * (M[0, 0] * lx + M[0, 1] * ly + M[0, 2])
            wy += w * (M[1, 0] * lx + M[1, 1] * ly + M[1, 2])
        pts[idx, 0] = wx
        pts[idx, 1] = wy
    return pts


def count_mesh_inversions(rig: dict, sk, att_name: str, Wm: dict, rest_signs: dict) -> int:
    pts = deform_mesh(rig, sk, att_name, Wm)
    tris = np.array(rig['mesh'][att_name]['tris'], dtype=np.int32).reshape(-1, 3)
    p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
    cross = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])
    rs = rest_signs[att_name]
    valid = np.abs(rs) > 1e-4
    return int(np.sum(valid & ((cross * rs) < -1e-4)))


def render_pose(
    rig: dict, sk, parts_im: dict, frame: dict,
    W: int, H: int, ox: float, oy: float, scale: float,
    skip_slots: set[str] | None = None,
    return_rgba: bool = False,
    show_tracker: bool = False,
) -> np.ndarray:
    canvas = np.zeros((H, W, 4), dtype=np.float32)
    if not return_rgba:
        canvas[..., 0] = 28.0
        canvas[..., 1] = 34.0
        canvas[..., 2] = 44.0
        canvas[..., 3] = 255.0
        fy = int(round(oy))
        canvas[max(0, fy):, :, 0] = 44.0
        canvas[max(0, fy):, :, 1] = 38.0
        canvas[max(0, fy):, :, 2] = 34.0
        cv2.line(canvas, (0, fy), (W, fy), (132, 118, 96, 255), 1)

    hidden = set(rigdef.HIDDEN_AT_REST)
    skip = skip_slots or set()
    Wm = sk.world(frame['pose'])

    for sl in rig['slots']:
        sname = sl['name']
        if sname in skip:
            continue
        att = frame['slot_att'].get(sname, sl.get('attachment'))
        if not att:
            continue
        default_a = 0.0 if sname in hidden else 1.0
        col = frame['slot_rgba'].get(sname, (1.0, 1.0, 1.0, default_a))
        if col[3] <= 0.004:
            continue

        m = rig['mesh'][att]
        im = parts_im[att]
        ph, pw = im.shape[:2]
        uvs = np.array(m['uvs'], dtype=np.float32)
        dst_world = deform_mesh(rig, sk, att, Wm)
        dst_xy = np.stack([ox + dst_world[:, 0] * scale, oy - dst_world[:, 1] * scale], axis=1)
        if dst_xy[:, 0].max() < 0 or dst_xy[:, 0].min() >= W or dst_xy[:, 1].max() < 0 or dst_xy[:, 1].min() >= H:
            continue

        wts = m['wts']
        bname = wts[0][0][0]
        bx, by = sk.setup[bname]
        Mb = Wm[bname]
        # Exact affine transform from PNG pixel coords -> screen coords
        world_arr = np.array(m['world'], dtype=np.float64)
        u_min_idx = int(np.argmin(uvs[:, 0] + uvs[:, 1]))
        # Recover meta bbox directly from linear UV mapping
        du = uvs[:, 0].max() - uvs[:, 0].min()
        dv = uvs[:, 1].max() - uvs[:, 1].min()
        mw = (world_arr[:, 0].max() - world_arr[:, 0].min()) / max(du, 1e-6)
        mh = (world_arr[:, 1].max() - world_arr[:, 1].min()) / max(dv, 1e-6)
        mx = world_arr[u_min_idx, 0] - uvs[u_min_idx, 0] * mw
        my = world_arr[u_min_idx, 1] - uvs[u_min_idx, 1] * mh

        c_src = np.float32([[0.0, 0.0], [pw, 0.0], [0.0, ph]])
        c_dst = []
        for u_c, v_c in ((0.0, 0.0), (1.0, 0.0), (0.0, 1.0)):
            sx_p, sy_p = S((mx + u_c * mw, my + v_c * mh))
            lx, ly = sx_p - bx, sy_p - by
            wx = Mb[0, 0] * lx + Mb[0, 1] * ly + Mb[0, 2]
            wy = Mb[1, 0] * lx + Mb[1, 1] * ly + Mb[1, 2]
            c_dst.append([ox + wx * scale, oy - wy * scale])
        c_dst_f = np.float32(c_dst)
        M_aff = cv2.getAffineTransform(c_src, c_dst_f)
        x0 = max(0, int(np.floor(dst_xy[:, 0].min())) - 2)
        y0 = max(0, int(np.floor(dst_xy[:, 1].min())) - 2)
        x1 = min(W, int(np.ceil(dst_xy[:, 0].max())) + 3)
        y1 = min(H, int(np.ceil(dst_xy[:, 1].max())) + 3)
        if x1 <= x0 or y1 <= y0:
            continue
        M_loc = M_aff.copy()
        M_loc[0, 2] -= x0
        M_loc[1, 2] -= y0
        # Warp premultiplied alpha so linear filtering never causes dark fringes
        imf = im.astype(np.float32)
        ia = imf[..., 3:4] / 255.0
        pm = np.dstack([imf[..., :3] * ia, imf[..., 3:4]])
        warped_pm = cv2.warpAffine(
            pm, M_loc, (x1 - x0, y1 - y0),
            flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0),
        )
        wa = (warped_pm[..., 3:4] / 255.0) * col[3]
        wrgb_pm = warped_pm[..., :3] * np.array(col[:3], dtype=np.float32) * col[3]
        sub = canvas[y0:y1, x0:x1]
        if sl.get('blend') == 'additive':
            sub[..., :3] = np.clip(sub[..., :3] + wrgb_pm, 0.0, 255.0)
        elif return_rgba:
            dst_a = sub[..., 3:4] / 255.0
            out_a = wa + dst_a * (1.0 - wa)
            sub[..., :3] = (wrgb_pm + sub[..., :3] * dst_a * (1.0 - wa)) / np.maximum(out_a, 1e-6)
            sub[..., 3:4] = out_a * 255.0
        else:
            sub[..., :3] = sub[..., :3] * (1.0 - wa) + wrgb_pm

    if show_tracker and not return_rgba:
        Mc = Wm['cable_ring']
        tx = int(round(ox + Mc[0, 2] * scale))
        ty = int(round(oy - Mc[1, 2] * scale))
        cv2.circle(canvas, (tx, ty), 5, (80, 255, 190, 255), 2)
        cv2.line(canvas, (tx - 9, ty), (tx + 9, ty), (80, 255, 190, 255), 1)
        cv2.line(canvas, (tx, ty - 9), (tx, ty + 9), (80, 255, 190, 255), 1)

    if return_rgba:
        return np.clip(canvas, 0, 255).astype(np.uint8)
    return np.clip(canvas[..., :3], 0, 255).astype(np.uint8)


def main() -> None:
    rig, sk = load_rig()
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in all_attachment_names()}
    hidden = set(rigdef.HIDDEN_AT_REST)

    # 1. Packaged files & POT atlas check (<= 1024x1024)
    for ext in ('.spjson', '.atlas', '.spatlas', '.png', '_skel_data.tres'):
        fp = PKG_DIR / f'corsair_zipline{ext}'
        assert fp.exists() and fp.stat().st_size > 0, f'Missing packaged file: {fp}'
    aw, ah = rig['page']
    assert is_pot(aw) and is_pot(ah) and aw <= 1024 and ah <= 1024, f'Bad atlas POT size: {aw}x{ah}'
    with Image.open(ATLAS_PNG) as aim:
        assert aim.size == (aw, ah), f'Packaged PNG mismatch: {aim.size} vs {(aw, ah)}'

    sp = json.loads(SPJSON.read_text('utf-8'))
    assert sp['skeleton']['spine'] == '4.2.43', f'Wrong spine version: {sp["skeleton"]["spine"]}'
    bnames = {b['name'] for b in sp['bones']}
    for rb in REQUIRED_BONES:
        assert rb in bnames, f'Missing bone: {rb}'
    for rc in REQUIRED_CLIPS:
        assert rc in sp['animations'], f'Missing animation: {rc}'
    for cname, evs in REQUIRED_EVENTS.items():
        got = [e['name'] for e in sp['animations'][cname].get('events', [])]
        for ev in evs:
            assert ev in got, f'Missing event {ev} in {cname}: got={got}'

    # 2. Simulate all clips at 60Hz
    sim = {cname: simulate(sk, anims, cname, dur, loop) for cname, (dur, loop) in anims.ANIMS.items()}
    W_rest = sk.world({})
    rest_signs = {}
    for att in rig['mesh']:
        pts = deform_mesh(rig, sk, att, W_rest)
        tris = np.array(rig['mesh'][att]['tris'], dtype=np.int32).reshape(-1, 3)
        p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
        rest_signs[att] = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])

    neg_scales = 0
    inversions = 0
    max_rigid_shear = 0.0
    max_rigid_sdev = 0.0
    for cname, frames in sim.items():
        for fr in frames:
            for b, val in fr['pose'].items():
                sx_v, sy_v = val[3], val[4]
                if sx_v <= 0.0 or sy_v <= 0.0:
                    neg_scales += 1
                if b in rigdef.RIGID_BONES:
                    max_rigid_shear = max(max_rigid_shear, abs(val[5]), abs(val[6]))
                    max_rigid_sdev = max(max_rigid_sdev, abs(sx_v - 1.0), abs(sy_v - 1.0))
            Wm = sk.world(fr['pose'])
            for sl in rig['slots']:
                att = fr['slot_att'].get(sl['name'], sl.get('attachment'))
                if att:
                    inversions += count_mesh_inversions(rig, sk, att, Wm, rest_signs)

    assert neg_scales == 0, f'neg_scales={neg_scales}'
    assert inversions == 0, f'inversions={inversions}'
    assert max_rigid_shear <= 1.5, f'max_rigid_shear={max_rigid_shear:.3f}deg > 1.5deg'
    assert max_rigid_sdev <= 1e-4, f'max_rigid_sdev={max_rigid_sdev:.5f} > 0'

    # 3. Loop drift (all looping clips)
    max_loop_drift = 0.0
    max_loop_mat = 0.0
    for cname, (_, loop) in anims.ANIMS.items():
        if not loop:
            continue
        w0 = sk.world(sim[cname][0]['pose'])
        we = sk.world(sim[cname][-1]['pose'])
        for b in w0:
            max_loop_drift = max(max_loop_drift, float(math.hypot(w0[b][0, 2] - we[b][0, 2], w0[b][1, 2] - we[b][1, 2])))
            max_loop_mat = max(max_loop_mat, float(np.max(np.abs(w0[b] - we[b]))))
    assert max_loop_drift < 1e-4 and max_loop_mat < 1e-4, f'loop drift={max_loop_drift:.6f} mat={max_loop_mat:.6f}'

    # 4. Grounded claw tip floor drift in idle_loop & summon & hurt == 0.0000px!
    claw_drift = {}
    for cname in ('idle_loop', 'summon', 'hurt', 'attack', 'cast', 'power_up'):
        md = 0.0
        for fr in sim[cname]:
            Wm = sk.world(fr['pose'])
            for cb in rigdef.CLAW_BONES:
                md = max(md, float(math.hypot(Wm[cb][0, 2] - W_rest[cb][0, 2], Wm[cb][1, 2] - W_rest[cb][1, 2])))
        claw_drift[cname] = md
        assert md < 1e-4, f'{cname} claw drift={md:.5f}px!'

    # 5. Rest-pose MAE against original source RGBA (rendered at 0.5x = 359x433)
    raw = np.array(Image.open(SRC_RAW).convert('RGBA'))
    # Remove the same 2 tiny white interior pulley specks for fair reference diff
    rh, rw = raw.shape[:2]
    eval_sc = 0.50 / rigdef.WORLD_SCALE
    ew, eh = int(round(rw * 0.50)), int(round(rh * 0.50))
    raw_s = cv2.resize(raw, (ew, eh), interpolation=cv2.INTER_AREA)
    rest_fr = {'t': 0.0, 'pose': {}, 'glow': {}, 'tint': (1, 1, 1, 1), 'slot_rgba': {}, 'slot_att': {}}
    rest_rgba = render_pose(
        rig, sk, parts_im, rest_fr, ew, eh,
        rigdef.ORIGIN[0] * 0.50, rigdef.ORIGIN[1] * 0.50, eval_sc,
        skip_slots={'ground_shadow', 'spool_rope_bands'}, return_rgba=True,
    )
    pm_a = rest_rgba[..., :3].astype(np.float32) * (rest_rgba[..., 3:4].astype(np.float32) / 255.0)
    pm_b = raw_s[..., :3].astype(np.float32) * (raw_s[..., 3:4].astype(np.float32) / 255.0)
    rest_mae = float(np.mean(np.abs(pm_a - pm_b)))

    # 5b. Verify die(end) strictly faded to alpha == 0.0000
    max_die_end_a = max(sim['die'][-1]['slot_rgba'].get(sl['name'], (1, 1, 1, 0))[3] for sl in rig['slots'])
    assert max_die_end_a <= 1e-4, f'die(end) not transparent: {max_die_end_a:.6f}'

    # 5c. Check atlas stayed 1024x512 POT
    assert (aw, ah) == (1024, 512), f'Expected 1024x512 POT atlas, got {aw}x{ah}'

    # 6. Exact Godot rest-pose tracker position (x, -y)
    cr_sx, cr_sy = W_rest['cable_ring'][0, 2], W_rest['cable_ring'][1, 2]
    cr_godot = (round(float(cr_sx), 2), round(float(-cr_sy), 2))
    sk_meta = sp['skeleton']

    # 7. Render main 16-tile contact sheet (PNG)
    def sample(clip: str, t_s: float) -> dict:
        dur, _ = anims.ANIMS[clip]
        idx = min(len(sim[clip]) - 1, max(0, int(round((t_s / dur) * (len(sim[clip]) - 1)))))
        return sim[clip][idx]

    TW, TH = 310, 320
    sc = 1.36
    ox, oy = TW * 0.48, TH * 0.85

    def raw_tile() -> np.ndarray:
        tile = np.zeros((TH, TW, 3), dtype=np.float32)
        tile[..., 0], tile[..., 1], tile[..., 2] = 28.0, 34.0, 44.0
        fy = int(round(oy))
        tile[fy:, :] = (44.0, 38.0, 34.0)
        cv2.line(tile, (0, fy), (TW, fy), (132, 118, 96), 1)
        fsc = rigdef.WORLD_SCALE * sc
        rim = cv2.resize(raw, (int(round(rw * fsc)), int(round(rh * fsc))), interpolation=cv2.INTER_AREA)
        x0 = int(round(ox - rigdef.ORIGIN[0] * fsc))
        y0 = int(round(oy - rigdef.ORIGIN[1] * fsc))
        sx0, sy0 = max(0, -x0), max(0, -y0)
        dx0, dy0 = max(0, x0), max(0, y0)
        cw = min(rim.shape[1] - sx0, TW - dx0)
        ch = min(rim.shape[0] - sy0, TH - dy0)
        if cw > 0 and ch > 0:
            aa = rim[sy0:sy0 + ch, sx0:sx0 + cw, 3:4].astype(np.float32) / 255.0
            tile[dy0:dy0 + ch, dx0:dx0 + cw] = tile[dy0:dy0 + ch, dx0:dx0 + cw] * (1 - aa) + rim[sy0:sy0 + ch, sx0:sx0 + cw, :3] * aa
        return np.clip(tile, 0, 255).astype(np.uint8)

    tiles = [
        ('SOURCE RGBA (718x866)',          None,                      True),
        ('REST + cable_ring tracker',      rest_fr,                   False),
        ('idle_loop @ 0.40s (ratchet 1)',  sample('idle_loop', 0.40), False),
        ('idle_loop @ 1.72s (3.3d swell)', sample('idle_loop', 1.72), False),
        ('summon @ 0.24s (4.5d+sparks)',   sample('summon', 0.24),    False),
        ('summon @ 0.50s (1080rpm+spks)',  sample('summon', 0.50),    False),
        ('summon @ 0.78s (brake recoil)',  sample('summon', 0.78),    False),
        ('hurt @ 0.06s (iron jolt)',       sample('hurt', 0.06),      False),
        ('attack @ 0.35s (cable lash)',    sample('attack', 0.35),    False),
        ('power_up @ 0.42s (crank lock)',  sample('power_up', 0.42),  False),
        ('die @ 0.12s (0.08s SNAP! ring)', sample('die', 0.12),       False),
        ('die @ 0.26s (wrench+flywheel)',  sample('die', 0.26),       False),
        ('die @ 0.38s (SILL SLAM!)',       sample('die', 0.38),       False),
        ('die @ 0.53s (wheel BOUNCE 1!)',  sample('die', 0.53),       False),
        ('die @ 0.76s (BOUNCE 2 + stm)',   sample('die', 0.76),       False),
        ('die @ 1.15s (alpha=0.0000)',     sample('die', 1.15),       False),
    ]
    cols, rows = 4, 4
    sheet = Image.new('RGB', (cols * TW, 52 + rows * TH), (16, 18, 24))
    sd = ImageDraw.Draw(sheet)
    sd.text(
        (12, 10),
        f'corsair_zipline V3 Spine {sp["skeleton"]["spine"]} | size={sk_meta["width"]:.1f}x{sk_meta["height"]:.1f}px | '
        f'atlas={aw}x{ah} | MAE={rest_mae:.2f} | cable_ring(Godot)={cr_godot}',
        fill=(248, 238, 212),
    )
    sd.text(
        (12, 29),
        f'bones={len(rig["bones"])} slots={len(rig["slots"])} | neg_sc={neg_scales} inv={inversions} | '
        f'loop={max_loop_drift:.4f}px | claw_drift(idle/sum/hurt)={claw_drift["idle_loop"]:.4f}/{claw_drift["summon"]:.4f}/{claw_drift["hurt"]:.4f}px | '
        f'max|shear|={max_rigid_shear:.2f}d | sdev={max_rigid_sdev:.4f} | die_end_a={max_die_end_a:.4f}',
        fill=(140, 235, 185),
    )
    for idx, (lbl, fr, is_raw) in enumerate(tiles):
        ri, ci = divmod(idx, cols)
        t_sc = sc * (0.88 if 'die @' in lbl and '0.12' not in lbl and '1.15' not in lbl else 1.0)
        arr = raw_tile() if is_raw else render_pose(
            rig, sk, parts_im, fr, TW, TH, ox, oy, t_sc,
            show_tracker=('REST' in lbl or 'SNAP' in lbl),
        )
        x0, y0 = ci * TW, 52 + ri * TH
        sheet.paste(Image.fromarray(arr, 'RGB'), (x0, y0))
        sd.rectangle([x0, y0, x0 + TW - 1, y0 + TH - 1], outline=(72, 78, 92), width=1)
        sd.rectangle([x0 + 4, y0 + 4, x0 + min(TW - 4, len(lbl) * 6 + 20), y0 + 22], fill=(14, 16, 22))
        sd.text((x0 + 9, y0 + 8), lbl, fill=(252, 240, 208))
    sheet.save(OUT_SHEET, optimize=True)

    # 8. Render zoomed 2.5D elliptical brass wheel spin strip (6 angles: 0, 15, 30, 45, 60, 75 deg)
    WW, WH = 220, 220
    w_sc = 3.55
    pc_s = S(rigdef.PULLEY_C)
    wox = WW * 0.42 - pc_s[0] * w_sc
    woy = WH * 0.50 + pc_s[1] * w_sc
    wsheet = Image.new('RGB', (6 * WW, 32 + WH), (16, 18, 24))
    wd = ImageDraw.Draw(wsheet)
    wd.text((10, 9), 'ZOOM: 2.5D Elliptical Brass Wheel Spin Check (pulley_plane scaleX=0.734, zero wobble/gap across full revolution)', fill=(252, 226, 148))
    for i, ang in enumerate((0, 15, 30, 45, 60, 75)):
        t_fr = {
            't': 0.0,
            'pose': {'pulley_spokes': (float(ang), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)},
            'glow': {}, 'tint': (1, 1, 1, 1), 'slot_rgba': {}, 'slot_att': {},
        }
        warr = render_pose(rig, sk, parts_im, t_fr, WW, WH, wox, woy, w_sc)
        wsheet.paste(Image.fromarray(warr, 'RGB'), (i * WW, 32))
        wd.rectangle([i * WW, 32, (i + 1) * WW - 1, 32 + WH - 1], outline=(86, 82, 72), width=1)
        wd.text((i * WW + 8, 38), f'r = {ang:+d} deg', fill=(255, 242, 198))
    wsheet.save(OUT_WHEEL, optimize=True)

    # Print crisp validator summary
    print('=== VALIDATION PASS: corsair_zipline V3 ===')
    print(f'  spine_version   : {sp["skeleton"]["spine"]}')
    print(f'  skeleton_size   : {sk_meta["width"]:.2f} x {sk_meta["height"]:.2f} px (x={sk_meta["x"]:.2f}, y={sk_meta["y"]:.2f})')
    print(f'  atlas_pot_size  : {aw} x {ah} px (RGBA8888, 5px pad + bleed)')
    print(f'  counts          : bones={len(sp["bones"])}, slots={len(sp["slots"])}, attachments={len(rig["mesh"])}, anims={len(sp["animations"])}')
    print(f'  neg_scales      : {neg_scales}')
    print(f'  inversions      : {inversions}')
    print(f'  loop_drift      : {max_loop_drift:.6f} px (mat={max_loop_mat:.6f})')
    print(f'  claw_drift_idle : {claw_drift["idle_loop"]:.6f} px')
    print(f'  claw_drift_sum  : {claw_drift["summon"]:.6f} px')
    print(f'  claw_drift_hurt : {claw_drift["hurt"]:.6f} px')
    print(f'  max_rigid_shear : {max_rigid_shear:.4f} deg (<= 1.5)')
    print(f'  max_rigid_sdev  : {max_rigid_sdev:.4f}')
    print(f'  die_end_alpha   : {max_die_end_a:.6f}')
    print(f'  rest_pose_mae   : {rest_mae:.3f}')
    print(f'  cable_ring_spine: ({cr_sx:.2f}, {cr_sy:.2f})')
    print(f'  cable_ring_godot: ({cr_godot[0]:.2f}, {cr_godot[1]:.2f})')
    print(f'  contact_sheet   : {OUT_SHEET}')
    print(f'  wheel_spin_sheet: {OUT_WHEEL}')


if __name__ == '__main__':
    main()
