"""60Hz Mesh-Deformed Motion Validator, 16-Pose Audit Sheet & 24-Frame Motion Arcs Strip for ThingsStillLifeFrame."""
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

SPJSON = ROOT / 'STS2_Things/animations/monsters/still_life_frame/still_life_frame.spjson'
OUT_AUDIT = HERE / 'out/pose_audit.jpg'
OUT_ARCS = HERE / 'out/motion_arcs_audit.jpg'

EXPECTED_CLIPS = {
    'idle_loop': 2.40,
    'cast':      1.10,
    'attack':    1.05,
    'hurt':      0.48,
    'die':       0.95,
    'power_up':  1.10,
    'summon':    0.78,
    'revive':    0.78,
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


def render_pose(rig, sk, parts_im, frame, W=380, H=350, ox=198, oy=314, scale=0.28):
    canvas = np.zeros((H, W, 4), dtype=np.float32)
    canvas[..., 0] = 30.0
    canvas[..., 1] = 34.0
    canvas[..., 2] = 44.0
    canvas[..., 3] = 255.0
    # Floor line at Spine y = 0
    cv2.line(canvas, (0, oy), (W, oy), (108, 114, 132, 255), 1)
    cv2.line(canvas, (ox, oy - 8), (ox, oy + 8), (130, 140, 160, 255), 1)

    Wm = sk.world(frame['pose'])
    gt = frame['tint'] if len(frame['tint']) == 4 else tuple(frame['tint']) + (1.0,)
    for sl in rig['slots']:
        sname = sl['name']
        att = resolve_slot_attachment(sl, frame)
        if not att:
            continue
        if sname in rigdef.GLOW_OF:
            ov = frame['slot_rgba'].get(sname, (1.0, 1.0, 1.0, 1.0))
            a_val = frame['glow'].get(sname, 0.0) * rigdef.GLOW_ALPHA * gt[3] * ov[3]
            col = (ov[0], ov[1], ov[2], a_val)
        else:
            default_a = 0.0 if sname in rigdef.HIDDEN_AT_REST else 1.0
            ov = frame['slot_rgba'].get(sname, (1.0, 1.0, 1.0, default_a))
            col = (gt[0] * ov[0], gt[1] * ov[1], gt[2] * ov[2], gt[3] * ov[3])
        if col[3] <= 0.01:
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

    neg_scales = 0
    inversions = 0
    inv_samples: list[str] = []
    max_loop_drift = 0.0
    max_stance_err = 0.0
    die_floor_mins: dict[str, float] = {}

    all_sim = {}
    for cname, dur, loop in anims.CLIPS:
        frames = simulate(sk, anims, cname, dur, loop)
        all_sim[cname] = frames

        for fr in frames:
            tt = fr['t']
            for _, v in fr['pose'].items():
                if v[3] <= 0.0 or v[4] <= 0.0:
                    neg_scales += 1

            Wm = sk.world(fr['pose'])
            for sl in rig['slots']:
                sname = sl['name']
                if sname in rigdef.GLOW_OF:
                    continue
                default_a = 0.0 if sname in rigdef.HIDDEN_AT_REST else 1.0
                ov = fr['slot_rgba'].get(sname, (1.0, 1.0, 1.0, default_a))
                if ov[3] <= 0.01:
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

        if loop:
            w0 = sk.world(frames[0]['pose'])
            w1 = sk.world(frames[-1]['pose'])
            drift = _max_bone_diff(w0, w1)
            max_loop_drift = max(max_loop_drift, drift)
            assert drift < 0.05, f'Loop drift on {cname}: {drift:.4f}px'

        if cname == 'die':
            Wm_end = sk.world(frames[-1]['pose'])
            for att_check in (
                'frame_canvas_bg', 'frame_rim_front', 'skull_cranium', 'pitcher',
                'fruit_left', 'pear', 'fruit_right', 'candle_body',
                'paint_drip_gold', 'paint_drip_plum',
            ):
                pts = deform_mesh(rig, sk, att_check, Wm_end)
                die_floor_mins[att_check] = round(float(pts[:, 1].min()), 2)
            # Confirm flame & eyes completely extinguished at end of die, AND candle_smoke visibly active!
            end_fr = frames[-1]
            assert end_fr['slot_rgba'].get('skull_eyes', (1, 1, 1, 1))[3] < 0.005, 'die end: skull_eyes not extinguished!'
            assert end_fr['slot_rgba'].get('candle_flame', (1, 1, 1, 1))[3] < 0.005, 'die end: candle_flame not extinguished!'
            assert end_fr['glow'].get('eye_glow', 0.0) < 0.005, 'die end: eye_glow not extinguished!'
            assert end_fr['glow'].get('flame_glow', 0.0) < 0.005, 'die end: flame_glow not extinguished!'
            assert end_fr['slot_rgba'].get('candle_smoke', (1, 1, 1, 0))[3] > 0.30, 'die end: candle_smoke should be visible!'

    # Verify seamless stance continuity at start & end of all action clips!
    w_rest = sk.world(all_sim['idle_loop'][0]['pose'])
    for cname, check_start, check_end in [
        ('cast', True, True),
        ('attack', True, True),
        ('hurt', True, True),
        ('die', True, False),
        ('power_up', True, True),
        ('summon', False, True),
        ('revive', False, True),
    ]:
        if check_start:
            max_stance_err = max(max_stance_err, _max_bone_diff(sk.world(all_sim[cname][0]['pose']), w_rest))
        if check_end:
            max_stance_err = max(max_stance_err, _max_bone_diff(sk.world(all_sim[cname][-1]['pose']), w_rest))

    pw, ph = rig['page']
    print(
        f'60Hz validation: clips={len(anims.CLIPS)}, bones={len(rig["bones"])}, atlas={pw}x{ph}, '
        f'neg_scales={neg_scales}, inversions={inversions}, '
        f'max_loop_drift={max_loop_drift:.4f}px, max_stance_err={max_stance_err:.4f}px'
    )
    if inv_samples:
        print('Inversion samples:', ', '.join(inv_samples))
    print(f'Die final floor min_y (Spine Y-up, floor=0): {die_floor_mins}')

    # Always render BOTH audit sheets BEFORE asserting so we can visually inspect immediately!
    # 1. 16-pose contact sheet -> out/pose_audit.jpg
    samples = [
        ('idle 0.00 REST',         'idle_loop', 0.00),
        ('idle 0.50 WATCH LEFT',   'idle_loop', 0.50),
        ('idle 1.15 GLANCE UP-R',  'idle_loop', 1.15),
        ('idle 1.60 YAWN+BLINK',   'idle_loop', 1.60),

        ('cast 0.26 LIFT+REAR',    'cast',      0.26),
        ('cast 0.48 POUR HIT',     'cast',      0.48),
        ('cast 0.60 S-WAVE+DRIP',  'cast',      0.60),
        ('cast 0.88 LAND JOSTLE',  'cast',      0.88),

        ('attack 0.30 INHALE+JAW', 'attack',    0.30),
        ('attack 0.46 LUNGE+SPIT', 'attack',    0.46),
        ('attack 0.52 HIT-STOP',   'attack',    0.52),
        ('attack 0.64 FRUIT HOP',  'attack',    0.64),

        ('hurt 0.08 WOOD-RACK',    'hurt',      0.08),
        ('hurt 0.16 AIRBORNE',     'hurt',      0.16),
        ('die 0.18 SNUFF+SMOKE',   'die',       0.18),
        ('die 0.95 TUMBLE HEAP',   'die',       0.95),
    ]
    cw, ch = 380, 350
    sheet = Image.new('RGB', (cw * 4, ch * 4), (22, 26, 34))
    for idx, (lbl, cname, tt) in enumerate(samples):
        frames = all_sim[cname]
        fi = min(len(frames) - 1, int(round(tt * 60)))
        tile = Image.fromarray(render_pose(rig, sk, parts_im, frames[fi], cw, ch, scale=0.27))
        dr = ImageDraw.Draw(tile)
        dr.rectangle((6, 6, 228, 28), fill=(15, 18, 24))
        dr.text((12, 11), lbl, fill=(255, 232, 140))
        dr.rectangle((0, 0, cw - 1, ch - 1), outline=(58, 64, 78))
        sheet.paste(tile, ((idx % 4) * cw, (idx // 4) * ch))

    OUT_AUDIT.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(OUT_AUDIT, quality=93)
    print(f'Saved 16-pose audit sheet -> {OUT_AUDIT}')

    # 2. 30-frame dense multi-clip motion arcs strip (idle_loop, cast, attack, hurt, die) -> out/motion_arcs_audit.jpg
    arc_rows = [
        ('idle_loop', [0.00, 0.45, 0.96, 1.44, 1.85, 2.20]),
        ('cast',      [0.14, 0.26, 0.40, 0.48, 0.62, 0.88]),
        ('attack',    [0.16, 0.30, 0.42, 0.46, 0.54, 0.66]),
        ('hurt',      [0.05, 0.09, 0.15, 0.22, 0.31, 0.40]),
        ('die',       [0.10, 0.20, 0.44, 0.54, 0.68, 0.95]),
    ]
    aw, ah = 340, 310
    arc_sheet = Image.new('RGB', (aw * 6, ah * 5), (22, 26, 34))
    for r_idx, (cname, ts) in enumerate(arc_rows):
        frames = all_sim[cname]
        for c_idx, tt in enumerate(ts):
            fi = min(len(frames) - 1, int(round(tt * 60)))
            tile = Image.fromarray(render_pose(rig, sk, parts_im, frames[fi], aw, ah, ox=176, oy=276, scale=0.24))
            dr = ImageDraw.Draw(tile)
            dr.rectangle((6, 6, 212, 28), fill=(15, 18, 24))
            dr.text((12, 11), f'{cname}  t={tt:.2f}s', fill=(165, 236, 255))
            dr.rectangle((0, 0, aw - 1, ah - 1), outline=(58, 64, 78))
            arc_sheet.paste(tile, (c_idx * aw, r_idx * ah))
    arc_sheet.save(OUT_ARCS, quality=93)
    print(f'Saved 30-frame motion arcs audit -> {OUT_ARCS}')

    assert neg_scales == 0, f'Found {neg_scales} non-positive scales!'
    assert inversions == 0, f'Found {inversions} inverted triangles! Samples: {inv_samples}'
    assert max_stance_err <= 0.05, f'Stance continuity error {max_stance_err:.4f}px > 0.05px!'
    fmin = die_floor_mins['frame_rim_front']
    assert 0.0 <= fmin <= 20.0, f'die final frame_rim_front min_y={fmin} out of grounded range [0, 20]!'
    for part_k, val_y in die_floor_mins.items():
        assert val_y >= 0.0, f'die final {part_k} sinks below floor: min_y={val_y}!'
    print('ALL VALIDATION ASSERTIONS PASSED!')


if __name__ == '__main__':
    main()
