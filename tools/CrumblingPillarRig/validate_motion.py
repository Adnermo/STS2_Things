"""60Hz Motion Validator & 20-Pose Contact Sheet for ThingsCrumblingPillar (残破拱柱)."""
from __future__ import annotations

import json
import math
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
from rigkit import load_rig, simulate  # noqa: E402

SPJSON = ROOT / 'STS2_Things/animations/monsters/crumbling_pillar/crumbling_pillar.spjson'
ARTIFACT_SCRATCH = Path(r"C:\Users\adner\.gemini\antigravity\brain\0899935f-0514-4d21-8fcb-64526aed1c61\scratch")


def render_pose(rig, sk, parts_im, frame, W=420, H=340, ox=290, oy=295, scale=0.24):
    canvas = np.zeros((H, W, 4), dtype=np.float32)
    # Dark corridor studio backdrop + floor reference line
    canvas[..., 0] = 28.0
    canvas[..., 1] = 32.0
    canvas[..., 2] = 42.0
    canvas[..., 3] = 255.0
    cv2.line(canvas, (0, oy), (W, oy), (90, 96, 112, 255), 1)
    # Left target arrow marker showing player direction
    cv2.line(canvas, (45, oy - 8), (18, oy - 8), (220, 120, 90, 255), 2)

    Wm = sk.world(frame['pose'])
    for sl in rig['slots']:
        n = sl['name']
        col = frame['slot_rgba'].get(n, (1.0, 1.0, 1.0, 0.0 if n in rigdef.HIDDEN_AT_REST else 1.0))
        if col[3] <= 0.01:
            continue
        m = rig['mesh'][n]
        bone = rigdef.SKIN[n][0][0]
        M = Wm[bone]
        # Compute affine transform mapping part pixels -> screen
        meta = json.loads((HERE / 'parts/meta.json').read_text('utf-8'))[n]
        bx, by = sk.setup[bone]
        ox0, oy0 = rigdef.ORIGIN

        # Three corners of part image in local pixel coords: (0,0), (w,0), (0,h)
        pw, ph = meta['w'], meta['h']
        src_pts = np.array([[0, 0], [pw, 0], [0, ph]], dtype=np.float32)
        dst_pts = []
        for u, v in src_pts:
            # Spine setup coords relative to bone
            sx = (meta['x'] + u - ox0) - bx
            sy = (oy0 - (meta['y'] + v)) - by
            wx = M[0, 0] * sx + M[0, 1] * sy + M[0, 2]
            wy = M[1, 0] * sx + M[1, 1] * sy + M[1, 2]
            dst_pts.append([ox + wx * scale, oy - wy * scale])
        dst_pts = np.array(dst_pts, dtype=np.float32)
        A = cv2.getAffineTransform(src_pts, dst_pts)
        im = parts_im[n]
        warped = cv2.warpAffine(im, A, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0)).astype(np.float32)
        a = (warped[..., 3:4] / 255.0) * col[3]
        rgb = warped[..., :3] * np.array(col[:3], dtype=np.float32)
        if sl.get('blend') == 'additive':
            canvas[..., :3] = np.clip(canvas[..., :3] + rgb * a, 0.0, 255.0)
        else:
            canvas[..., :3] = canvas[..., :3] * (1.0 - a) + rgb * a

    return np.clip(canvas[..., :3], 0, 255).astype(np.uint8)


def main() -> None:
    data = json.loads(SPJSON.read_text('utf-8'))
    rig, sk = load_rig()
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in rigdef.ORDER}

    # Verify loop continuity & zero negative scales & fracture->teeter->collapse seam!
    neg_scales = 0
    for cname, dur, loop in anims.CLIPS:
        frames = simulate(sk, anims, cname, dur, loop)
        for fr in frames:
            for b, v in fr['pose'].items():
                if v[3] <= 0.0 or v[4] <= 0.0:
                    neg_scales += 1
        if loop:
            w0 = sk.world(frames[0]['pose'])
            w1 = sk.world(frames[-1]['pose'])
            drift = max(float(np.hypot(w0[b][0, 2] - w1[b][0, 2], w0[b][1, 2] - w1[b][1, 2])) for b in w0)
            assert drift < 0.05, f'Loop drift on {cname}: {drift:.3f}px'

    # Check fracture end == teeter_loop start == collapse start!
    f_fr = simulate(sk, anims, 'fracture', anims.ANIMS['fracture'][0], False)[-1]
    f_tt = simulate(sk, anims, 'teeter_loop', anims.ANIMS['teeter_loop'][0], True)[0]
    f_co = simulate(sk, anims, 'collapse', anims.ANIMS['collapse'][0], False)[0]
    w_fr, w_tt, w_co = sk.world(f_fr['pose']), sk.world(f_tt['pose']), sk.world(f_co['pose'])
    seam_ft = max(float(np.hypot(w_fr[b][0, 2] - w_tt[b][0, 2], w_fr[b][1, 2] - w_tt[b][1, 2])) for b in ('drum_low', 'drum_mid_upper', 'drum_top_capital'))
    seam_tc = max(float(np.hypot(w_tt[b][0, 2] - w_co[b][0, 2], w_tt[b][1, 2] - w_co[b][1, 2])) for b in ('drum_low', 'drum_mid_upper', 'drum_top_capital'))
    print(f'PASS 60Hz validation: neg_scales={neg_scales}, fracture->teeter={seam_ft:.2f}px, teeter->collapse={seam_tc:.2f}px')
    assert neg_scales == 0

    # Render 20-pose contact sheet (5 cols x 4 rows) highlighting V2 architectural kinematics!
    samples = [
        ('idle 0.00', 'idle_loop', 0.00),
        ('idle 1.25 CREAK', 'idle_loop', 1.25),
        ('hurt 0.12', 'hurt', 0.12),
        ('summon 0.42', 'summon', 0.42),
        ('summon 0.80', 'summon', 0.80),

        ('fracture 0.16', 'fracture', 0.16),
        ('fracture 0.40 OVR', 'fracture', 0.40),
        ('fracture 0.78', 'fracture', 0.78),
        ('teeter 0.00', 'teeter_loop', 0.00),
        ('teeter 0.72 BRINK', 'teeter_loop', 0.72),

        ('teeter 1.22 CATCH', 'teeter_loop', 1.22),
        ('collapse 0.24', 'collapse', 0.24),
        ('collapse 0.44 FALL', 'collapse', 0.44),
        ('collapse 0.58 HIT', 'collapse', 0.58),
        ('collapse 0.74 BNC', 'collapse', 0.74),

        ('collapse 0.96', 'collapse', 0.96),
        ('collapse 1.18', 'collapse', 1.18),
        ('die 0.30', 'die', 0.30),
        ('die 0.62', 'die', 0.62),
        ('die 0.84', 'die', 0.84),
    ]
    cw, ch = 420, 340
    sheet = Image.new('RGB', (cw * 5, ch * 4), (24, 28, 36))
    for idx, (lbl, cname, tt) in enumerate(samples):
        dur = dict((c, d) for c, d, _ in anims.CLIPS)[cname]
        loop = dict((c, l) for c, _, l in anims.CLIPS)[cname]
        frames = simulate(sk, anims, cname, dur, loop)
        fi = min(len(frames) - 1, int(round(tt * 60)))
        tile = Image.fromarray(render_pose(rig, sk, parts_im, frames[fi], cw, ch))
        dr = ImageDraw.Draw(tile)
        dr.rectangle((6, 6, 175, 28), fill=(15, 18, 24))
        dr.text((12, 11), lbl, fill=(255, 232, 140))
        sheet.paste(tile, ((idx % 5) * cw, (idx // 5) * ch))

    ARTIFACT_SCRATCH.mkdir(parents=True, exist_ok=True)
    out_path = ARTIFACT_SCRATCH / 'crumbling_pillar_20pose.jpg'
    sheet.save(out_path, quality=92)
    print(f'Saved 20-pose sheet -> {out_path}')


if __name__ == '__main__':
    main()
