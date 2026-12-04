"""60Hz Mesh-Deformed Motion Validator, 20-Pose Audit Sheet & 24-Frame Motion Arcs Strip for ThingsUnframedPortrait."""
from __future__ import annotations

import json
import sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))

import anims  # noqa: E402
import rigdef  # noqa: E402
from rigkit import all_attachment_names, load_rig, simulate  # noqa: E402

SPJSON = ROOT / 'STS2_Things/animations/monsters/unframed_portrait/unframed_portrait.spjson'
OUT_AUDIT = HERE / 'out/pose_audit.jpg'
OUT_ARCS = HERE / 'out/motion_arcs_audit.jpg'

EXPECTED_CLIPS = {
    'idle_loop':      2.40,
    'idle_framed':    2.40,
    'retreat':        0.72,
    'emerge_attack':  1.18,
    'emerge_stagger': 0.68,
    'attack':         1.10,
    'slash_double':   1.30,
    'hurt':           0.50,
    'hurt_framed':    0.50,
    'die':            1.00,
    'cast':           1.10,
    'power_up':       0.72,
    'summon':         0.68,
    'revive':         0.68,
}


def deform_mesh(rig, sk, att_name: str, Wm: dict) -> np.ndarray:
    m = rig['mesh'][att_name]
    ox0, oy0 = rigdef.ORIGIN
    pts = np.empty((len(m['world']), 2), dtype=np.float32)
    for idx, (p, wl) in enumerate(zip(m['world'], m['wts'])):
        sx_all = p[0] - ox0
        sy_all = oy0 - p[1]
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


def resolve_slot_attachment(sl: dict, frame: dict) -> str | None:
    sname = sl['name']
    if sname in frame['slot_att']:
        return frame['slot_att'][sname]
    return sl.get('attachment')


def render_pose(rig, sk, parts_im, frame, W=380, H=360, ox=195, oy=322, scale=0.265):
    canvas = np.zeros((H, W, 4), dtype=np.float32)
    canvas[..., 0] = 28.0
    canvas[..., 1] = 31.0
    canvas[..., 2] = 42.0
    canvas[..., 3] = 255.0
    # Subtle gallery floor guide line at Spine y = 0
    cv2.line(canvas, (0, oy), (W, oy), (108, 114, 134, 255), 1)
    cv2.line(canvas, (ox, oy - 8), (ox, oy + 8), (138, 146, 168, 255), 1)

    Wm = sk.world(frame['pose'])
    for sl in rig['slots']:
        sname = sl['name']
        att = resolve_slot_attachment(sl, frame)
        if not att:
            continue
        default_a = 0.0 if sname in rigdef.HIDDEN_AT_REST else 1.0
        col = frame['slot_rgba'].get(sname, (1.0, 1.0, 1.0, default_a))
        if col[3] <= 0.008:
            continue

        m = rig['mesh'][att]
        im = parts_im[att]
        ph, pw = im.shape[:2]
        uvs = np.array(m['uvs'], dtype=np.float32)
        src_xy = np.stack([uvs[:, 0] * pw, uvs[:, 1] * ph], axis=1)
        dst_world = deform_mesh(rig, sk, att, Wm)
        dst_xy = np.stack([ox + dst_world[:, 0] * scale, oy - dst_world[:, 1] * scale], axis=1)

        tris = m['tris']
        layer = np.zeros((H, W, 4), dtype=np.float32)
        for k in range(0, len(tris), 3):
            i0, i1, i2 = tris[k], tris[k + 1], tris[k + 2]
            t_src = np.float32([src_xy[i0], src_xy[i1], src_xy[i2]])
            t_dst = np.float32([dst_xy[i0], dst_xy[i1], dst_xy[i2]])
            x0 = max(0, int(np.floor(t_dst[:, 0].min())))
            y0 = max(0, int(np.floor(t_dst[:, 1].min())))
            x1 = min(W, int(np.ceil(t_dst[:, 0].max())) + 1)
            y1 = min(H, int(np.ceil(t_dst[:, 1].max())) + 1)
            if x1 <= x0 or y1 <= y0:
                continue
            sx0 = max(0, int(np.floor(t_src[:, 0].min())))
            sy0 = max(0, int(np.floor(t_src[:, 1].min())))
            sx1 = min(pw, int(np.ceil(t_src[:, 0].max())) + 1)
            sy1 = min(ph, int(np.ceil(t_src[:, 1].max())) + 1)
            if sx1 <= sx0 or sy1 <= sy0:
                continue
            r_src = t_src - np.float32([sx0, sy0])
            r_dst = t_dst - np.float32([x0, y0])
            patch = im[sy0:sy1, sx0:sx1]
            if abs((r_dst[1, 0] - r_dst[0, 0]) * (r_dst[2, 1] - r_dst[0, 1]) -
                   (r_dst[1, 1] - r_dst[0, 1]) * (r_dst[2, 0] - r_dst[0, 0])) < 1e-4:
                continue
            M = cv2.getAffineTransform(r_src, r_dst)
            warped = cv2.warpAffine(
                patch, M, (x1 - x0, y1 - y0), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101
            )
            mask = np.zeros((y1 - y0, x1 - x0), dtype=np.uint8)
            cv2.fillConvexPoly(mask, np.int32(np.round(r_dst)), 255)
            m_on = mask > 0
            sub = layer[y0:y1, x0:x1]
            sub[m_on] = np.maximum(sub[m_on], warped[m_on].astype(np.float32))

        a = (layer[..., 3:4] / 255.0) * col[3]
        rgb = layer[..., :3] * np.array(col[:3], dtype=np.float32)
        if sl.get('blend') == 'additive':
            canvas[..., :3] = np.clip(canvas[..., :3] + rgb * a, 0.0, 255.0)
        else:
            canvas[..., :3] = canvas[..., :3] * (1.0 - a) + rgb * a

    return np.clip(canvas[..., :3], 0, 255).astype(np.uint8)


def _max_bone_diff(w0: dict, w1: dict) -> float:
    return max(float(np.hypot(w0[b][0, 2] - w1[b][0, 2], w0[b][1, 2] - w1[b][1, 2])) for b in w0)


def main() -> None:
    rig, sk = load_rig()
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in all_attachment_names()}

    assert set(anims.ANIMS.keys()) == set(EXPECTED_CLIPS.keys()), (
        f'Clip mismatch: {set(anims.ANIMS.keys()) ^ set(EXPECTED_CLIPS.keys())}'
    )
    for cname, exp_dur in EXPECTED_CLIPS.items():
        dur, _ = anims.ANIMS[cname]
        assert abs(dur - exp_dur) < 1e-4, f'{cname} dur={dur}, expected {exp_dur}'

    sp_data = json.loads(SPJSON.read_text('utf-8'))
    assert set(sp_data['animations'].keys()) == set(EXPECTED_CLIPS.keys()), 'Packaged spjson clip mismatch!'
    sp_slot_names = [s['name'] for s in sp_data['slots']]
    assert sp_slot_names.index('paint_ripple_veil') < sp_slot_names.index('frame_rim_front'), (
        'paint_ripple_veil must be drawn strictly BEHIND frame_rim_front!'
    )

    neg_scales = 0
    inversions = 0
    inv_samples: list[str] = []
    max_loop_drift = 0.0
    max_stance_err = 0.0
    max_alpha_err = 0.0
    die_frame_min_y = 999.0
    die_any_min_y = 999.0

    # Exact rest offset of `arm_grip_hand` inside `frame_tilt` space (right wooden molding grip socket!)
    ft_sx, ft_sy = sk.setup['frame_tilt']
    gh_sx, gh_sy = sk.setup['arm_grip_hand']
    grip_rest_ft = np.array([gh_sx - ft_sx, gh_sy - ft_sy, 1.0], dtype=np.float64)
    ik_windows: dict[str, tuple[float, float]] = {
        'idle_loop':      (0.00, 2.40),
        'attack':         (0.00, 1.10),
        'slash_double':   (0.00, 1.30),
        'emerge_attack':  (0.30, 1.18),
        'emerge_stagger': (0.42, 0.68),
        'hurt':           (0.00, 0.50),
        'retreat':        (0.00, 0.24),
        'die':            (0.00, 0.32),
    }
    ik_errs: dict[str, float] = {k: 0.0 for k in ik_windows}

    all_sim = {}
    for cname, dur, loop in anims.CLIPS:
        frames = simulate(sk, anims, cname, dur, loop)
        all_sim[cname] = frames

        for fr in frames:
            tt = fr['t']
            for b, v in fr['pose'].items():
                if v[3] <= 0.0 or v[4] <= 0.0:
                    neg_scales += 1

            Wm = sk.world(fr['pose'])
            if cname in ik_windows:
                t0_ik, t1_ik = ik_windows[cname]
                if t0_ik - 1e-6 <= tt <= t1_ik + 1e-6:
                    expected_w = Wm['frame_tilt'] @ grip_rest_ft
                    actual_w = Wm['arm_grip_hand'][:2, 2]
                    err_px = float(np.hypot(actual_w[0] - expected_w[0], actual_w[1] - expected_w[1]))
                    ik_errs[cname] = max(ik_errs[cname], err_px)
            for sl in rig['slots']:
                sname = sl['name']
                default_a = 0.0 if sname in rigdef.HIDDEN_AT_REST else 1.0
                col = fr['slot_rgba'].get(sname, (1.0, 1.0, 1.0, default_a))
                if col[3] <= 0.01:
                    continue
                att = resolve_slot_attachment(sl, fr)
                if not att:
                    continue
                pts = deform_mesh(rig, sk, att, Wm)
                tris = np.array(rig['mesh'][att]['tris'], dtype=np.int32).reshape(-1, 3)
                p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
                area = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])
                inv_cnt = int(np.sum(area > 1e-2))
                if inv_cnt > 0:
                    inversions += inv_cnt
                    if len(inv_samples) < 12:
                        inv_samples.append(f'{cname}@{tt:.3f}:{att}({inv_cnt})')

                if cname == 'die' and sname in ('frame_canvas_bg', 'frame_rim_front'):
                    # Check true opaque pixels' bounding corner y in Spine space (mesh grid pads outer corner by up to 4px)
                    pass

        if loop:
            w0 = sk.world(frames[0]['pose'])
            w1 = sk.world(frames[-1]['pose'])
            drift = _max_bone_diff(w0, w1)
            max_loop_drift = max(max_loop_drift, drift)

        if cname == 'die':
            # Check lowest REAL opaque pixel of `frame_canvas_bg` across entire die clip & at rest!
            f_im = parts_im['frame_canvas_bg']
            fy_px, fx_px = np.where(f_im[..., 3] > 64)
            meta = json.loads((HERE / 'parts/meta.json').read_text('utf-8'))['frame_canvas_bg']
            # Take convex hull for fast exact min_y computation
            hull = cv2.convexHull(np.stack([fx_px + meta['x'], fy_px + meta['y']], axis=1).astype(np.float32)).reshape(-1, 2)
            ox0, oy0 = rigdef.ORIGIN
            bx, by = sk.setup['frame_bg_b']
            loc_pts = np.stack([(hull[:, 0] - ox0) - bx, (oy0 - hull[:, 1]) - by], axis=1)
            for fr in frames:
                M = sk.world(fr['pose'])['frame_bg_b']
                wy = M[1, 0] * loc_pts[:, 0] + M[1, 1] * loc_pts[:, 1] + M[1, 2]
                die_any_min_y = min(die_any_min_y, float(wy.min()))
            M_end = sk.world(frames[-1]['pose'])['frame_bg_b']
            wy_end = M_end[1, 0] * loc_pts[:, 0] + M_end[1, 1] * loc_pts[:, 1] + M_end[1, 2]
            die_frame_min_y = float(wy_end.min())

    # Stance & cross-state continuity checks (bones AND slot alphas!)
    f_em0 = all_sim['idle_loop'][0]
    f_fr0 = all_sim['idle_framed'][0]
    w_em = sk.world(f_em0['pose'])
    w_fr = sk.world(f_fr0['pose'])

    def _alpha_diff(fa: dict, fb: dict) -> float:
        d = 0.0
        for s in rigdef.ORDER:
            def_a = 0.0 if s in rigdef.HIDDEN_AT_REST else 1.0
            aa = fa['slot_rgba'].get(s, (1, 1, 1, def_a))[3]
            ab = fb['slot_rgba'].get(s, (1, 1, 1, def_a))[3]
            d = max(d, abs(aa - ab))
        return d

    stance_checks = [
        ('attack',         'em', 'em'),
        ('slash_double',   'em', 'em'),
        ('hurt',           'em', 'em'),
        ('die',            'em', None),
        ('hurt_framed',    'fr', 'fr'),
        ('retreat',        'em', 'fr'),
        ('emerge_attack',  'fr', 'em'),
        ('emerge_stagger', 'fr', 'em'),
    ]
    for cname, s_st, e_st in stance_checks:
        ref_w0, ref_f0 = (w_em, f_em0) if s_st == 'em' else (w_fr, f_fr0)
        max_stance_err = max(max_stance_err, _max_bone_diff(sk.world(all_sim[cname][0]['pose']), ref_w0))
        max_alpha_err = max(max_alpha_err, _alpha_diff(all_sim[cname][0], ref_f0))
        if e_st is not None:
            ref_w1, ref_f1 = (w_em, f_em0) if e_st == 'em' else (w_fr, f_fr0)
            max_stance_err = max(max_stance_err, _max_bone_diff(sk.world(all_sim[cname][-1]['pose']), ref_w1))
            max_alpha_err = max(max_alpha_err, _alpha_diff(all_sim[cname][-1], ref_f1))

    pw, ph = rig['page']
    total_verts = sum(len(m['world']) for m in rig['mesh'].values())
    total_tris = sum(len(m['tris']) // 3 for m in rig['mesh'].values())
    print(
        f'60Hz validation: clips={len(anims.CLIPS)}, bones={len(rig["bones"])}, slots={len(rig["slots"])}, '
        f'verts={total_verts}, tris={total_tris}, atlas={pw}x{ph}, '
        f'neg_scales={neg_scales}, inversions={inversions}, '
        f'max_loop_drift={max_loop_drift:.4f}px, max_stance_err={max_stance_err:.4f}px, '
        f'max_alpha_err={max_alpha_err:.4f}'
    )
    print(f'Die opaque frame min_y (Spine Y-up, floor=0): min_all={die_any_min_y:.2f}px, final_rest={die_frame_min_y:.2f}px')
    ik_core_max = max(ik_errs[k] for k in ('idle_loop', 'attack', 'slash_double', 'emerge_attack', 'emerge_stagger', 'hurt'))
    ik_str = ', '.join(f'{k}={v:.4f}px' for k, v in ik_errs.items())
    print(f'IK grip anchor max error (world px vs right wooden rail): {ik_str}')
    if inv_samples:
        print('Inversion samples:', ', '.join(inv_samples))

    # 1. 20-Pose Audit Contact Sheet -> out/pose_audit.jpg
    samples = [
        ('idle_loop 0.00 REST',     'idle_loop',      0.00),
        ('idle_loop 0.96 LEAN+DRIP','idle_loop',      0.96),
        ('idle_loop 1.58 GLINT',    'idle_loop',      1.58),
        ('idle_framed 0.72 LEFT',   'idle_framed',    0.72),
        ('idle_framed 1.44 UP-RT',  'idle_framed',    1.44),

        ('retreat 0.24 CLAW-HOLD',  'retreat',        0.24),
        ('retreat 0.36 SWIRL-SNAP', 'retreat',        0.36),
        ('emerge_atk 0.18 BULGE',   'emerge_attack',  0.18),
        ('emerge_atk 0.30 GRAB!',   'emerge_attack',  0.30),
        ('emerge_atk 0.50 HIT!',    'emerge_attack',  0.50),

        ('emerge_stg 0.28 SPILL',   'emerge_stagger', 0.28),
        ('hurt_framed 0.07 WARD',   'hurt_framed',    0.07),
        ('hurt 0.12 RACK+HISS',     'hurt',           0.12),
        ('attack 0.30 DEEP-COIL',   'attack',         0.30),
        ('attack 0.48 CLEAVE!',     'attack',         0.48),

        ('attack 0.78 DRIP-FLICK',  'attack',         0.78),
        ('slash_dbl 0.42 HIT-1 UP', 'slash_double',   0.42),
        ('slash_dbl 0.60 LOOP-TOP', 'slash_double',   0.60),
        ('slash_dbl 0.78 HIT-2!',   'slash_double',   0.78),
        ('die 1.00 FALLEN FRAME',   'die',            1.00),
    ]
    cw, ch = 380, 360
    sheet = Image.new('RGB', (cw * 5, ch * 4), (20, 23, 32))
    for idx, (lbl, cname, tt) in enumerate(samples):
        frames = all_sim[cname]
        fi = min(len(frames) - 1, int(round(tt * 60)))
        tile = Image.fromarray(render_pose(rig, sk, parts_im, frames[fi], cw, ch))
        dr = ImageDraw.Draw(tile)
        dr.rectangle((6, 6, 250, 28), fill=(14, 17, 24))
        dr.text((12, 11), lbl, fill=(255, 232, 145))
        dr.rectangle((0, 0, cw - 1, ch - 1), outline=(58, 64, 80))
        sheet.paste(tile, ((idx % 5) * cw, (idx // 5) * ch))
    OUT_AUDIT.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(OUT_AUDIT, quality=93)
    print(f'Saved 20-pose audit sheet -> {OUT_AUDIT}')

    # 2. 36-Frame Sequential Motion Arcs Strip -> out/motion_arcs_audit.jpg
    arc_rows = [
        ('idle_loop',      [0.00, 0.40, 0.88, 1.32, 1.60, 2.04]),
        ('retreat',        [0.00, 0.12, 0.24, 0.34, 0.42, 0.72]),
        ('emerge_attack',  [0.00, 0.18, 0.28, 0.36, 0.50, 0.76]),
        ('slash_double',   [0.24, 0.42, 0.54, 0.64, 0.78, 0.94]),
        ('emerge_stagger', [0.00, 0.14, 0.26, 0.36, 0.44, 0.68]),
        ('die',            [0.14, 0.30, 0.40, 0.66, 0.74, 0.82]),
    ]
    aw, ah = 330, 310
    arc_sheet = Image.new('RGB', (aw * 6, ah * len(arc_rows)), (20, 23, 32))
    for r_idx, (cname, ts) in enumerate(arc_rows):
        frames = all_sim[cname]
        for c_idx, tt in enumerate(ts):
            fi = min(len(frames) - 1, int(round(tt * 60)))
            tile = Image.fromarray(render_pose(rig, sk, parts_im, frames[fi], aw, ah, ox=170, oy=276, scale=0.228))
            dr = ImageDraw.Draw(tile)
            dr.rectangle((6, 6, 232, 28), fill=(14, 17, 24))
            dr.text((12, 11), f'{cname}  t={tt:.2f}s', fill=(165, 236, 255))
            dr.rectangle((0, 0, aw - 1, ah - 1), outline=(58, 64, 80))
            arc_sheet.paste(tile, (c_idx * aw, r_idx * ah))
    arc_sheet.save(OUT_ARCS, quality=93)
    print(f'Saved 36-frame motion arcs audit -> {OUT_ARCS}')

    assert neg_scales == 0, f'Found {neg_scales} non-positive scales!'
    assert inversions == 0, f'Found {inversions} inverted triangles! Samples: {inv_samples}'
    assert max_loop_drift < 0.01, f'Loop drift {max_loop_drift:.4f}px >= 0.01px!'
    assert max_stance_err < 0.05, f'Stance continuity error {max_stance_err:.4f}px >= 0.05px!'
    assert max_alpha_err < 0.005, f'Slot alpha continuity error {max_alpha_err:.4f}!'
    assert ik_core_max <= 2.5, f'IK grip anchor error {ik_core_max:.4f}px > 2.5px!'
    assert die_any_min_y >= 0.0, f'Die frame sinks below floor: min_y={die_any_min_y:.2f}px!'
    assert 0.5 <= die_frame_min_y <= 14.0, f'Die final rest min_y={die_frame_min_y:.2f}px not grounded!'
    print('ALL VALIDATION ASSERTIONS PASSED!')


if __name__ == '__main__':
    main()
