"""60Hz Mesh-Deformed Motion Validator & 20-Pose Contact Sheet for ThingsCorridorMason (残廊石匠)."""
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
from rigkit import load_rig, simulate  # noqa: E402

SPJSON = ROOT / 'STS2_Things/animations/monsters/corridor_mason/corridor_mason.spjson'
ARTIFACT_SCRATCH = Path(r"C:\Users\adner\.gemini\antigravity\brain\0899935f-0514-4d21-8fcb-64526aed1c61\scratch")


def deform_mesh(rig, sk, slot_name: str, Wm: dict):
    m = rig['mesh'][slot_name]
    ox0, oy0 = rigdef.ORIGIN
    pts = []
    for p, wl in zip(m['world'], m['wts']):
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
        pts.append((wx, wy))
    return np.array(pts, dtype=np.float32)


def render_pose(rig, sk, parts_im, frame, W=400, H=340, ox=210, oy=295, scale=0.28):
    canvas = np.zeros((H, W, 4), dtype=np.float32)
    canvas[..., 0] = 28.0
    canvas[..., 1] = 32.0
    canvas[..., 2] = 42.0
    canvas[..., 3] = 255.0
    cv2.line(canvas, (0, oy), (W, oy), (90, 96, 112, 255), 1)

    Wm = sk.world(frame['pose'])
    for sl in rig['slots']:
        n = sl['name']
        if n in rigdef.GLOW_OF:
            a_val = frame['glow'].get(n, 0.0) * rigdef.GLOW_ALPHA
            col = (1.0, 1.0, 1.0, a_val)
        else:
            col = frame['slot_rgba'].get(n, (1.0, 1.0, 1.0, 0.0 if n in rigdef.HIDDEN_AT_REST else 1.0))
        if col[3] <= 0.01:
            continue

        m = rig['mesh'][n]
        im = parts_im[n]
        ph, pw = im.shape[:2]
        uvs = np.array(m['uvs'], dtype=np.float32)
        src_xy = np.stack([uvs[:, 0] * pw, uvs[:, 1] * ph], axis=1)
        dst_world = deform_mesh(rig, sk, n, Wm)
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
            M = cv2.getAffineTransform(r_src, r_dst)
            warped = cv2.warpAffine(patch, M, (x1 - x0, y1 - y0), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101)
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


def main() -> None:
    rig, sk = load_rig()
    all_parts = list(rigdef.ORDER) + list(rigdef.GLOW_OF)
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in all_parts}

    neg_scales = 0
    inversions = 0
    for cname, dur, loop in anims.CLIPS:
        frames = simulate(sk, anims, cname, dur, loop)
        for fi, fr in enumerate(frames):
            for b, v in fr['pose'].items():
                if v[3] <= 0.0 or v[4] <= 0.0:
                    neg_scales += 1
            if fi % 6 == 0:
                Wm = sk.world(fr['pose'])
                for sl in rig['slots']:
                    n = sl['name']
                    if n in rigdef.HIDDEN_AT_REST or n in rigdef.GLOW_OF:
                        continue
                    pts = deform_mesh(rig, sk, n, Wm)
                    tris = rig['mesh'][n]['tris']
                    # Check sign consistency vs setup pose
                    for k in range(0, len(tris), 3):
                        p0, p1, p2 = pts[tris[k]], pts[tris[k + 1]], pts[tris[k + 2]]
                        area = (p1[0] - p0[0]) * (p2[1] - p0[1]) - (p1[1] - p0[1]) * (p2[0] - p0[0])
                        if area > 1e-2:  # Setup triangles are CW in Y-up (area < 0)
                            inversions += 1
        if loop:
            w0 = sk.world(frames[0]['pose'])
            w1 = sk.world(frames[-1]['pose'])
            drift = max(float(np.hypot(w0[b][0, 2] - w1[b][0, 2], w0[b][1, 2] - w1[b][1, 2])) for b in w0)
            assert drift < 0.05, f'Loop drift on {cname}: {drift:.3f}px'

    print(f'PASS 60Hz validation: neg_scales={neg_scales}, inversions={inversions}')
    assert neg_scales == 0 and inversions == 0

    samples = [
        ('idle 0.00', 'idle_loop', 0.00),
        ('idle 0.55 HEFT', 'idle_loop', 0.55),
        ('idle 1.25 PEER', 'idle_loop', 1.25),
        ('idle 1.85', 'idle_loop', 1.85),
        ('hurt 0.12', 'hurt', 0.12),

        ('attack 0.15 ANT', 'attack', 0.15),
        ('attack 0.34 COIL', 'attack', 0.34),
        ('attack 0.46 HIT', 'attack', 0.46),
        ('attack 0.58 FTHRU', 'attack', 0.58),
        ('attack 0.90 REC', 'attack', 0.90),

        ('cast 0.20', 'cast', 0.20),
        ('cast 0.35 TAP1', 'cast', 0.35),
        ('cast 0.50 WIND2', 'cast', 0.50),
        ('cast 0.64 CLANG', 'cast', 0.64),
        ('build 0.42 STRAIN', 'build', 0.42),

        ('build 0.74 HEAVE', 'build', 0.74),
        ('build 0.95 SHOCK', 'build', 0.95),
        ('die 0.32', 'die', 0.32),
        ('die 0.68', 'die', 0.68),
        ('die 1.00', 'die', 1.00),
    ]
    cw, ch = 400, 340
    sheet = Image.new('RGB', (cw * 5, ch * 4), (24, 28, 36))
    for idx, (lbl, cname, tt) in enumerate(samples):
        dur, loop = anims.ANIMS[cname]
        frames = simulate(sk, anims, cname, dur, loop)
        fi = min(len(frames) - 1, int(round(tt * 60)))
        tile = Image.fromarray(render_pose(rig, sk, parts_im, frames[fi], cw, ch))
        dr = ImageDraw.Draw(tile)
        dr.rectangle((6, 6, 175, 28), fill=(15, 18, 24))
        dr.text((12, 11), lbl, fill=(255, 232, 140))
        sheet.paste(tile, ((idx % 5) * cw, (idx // 5) * ch))

    ARTIFACT_SCRATCH.mkdir(parents=True, exist_ok=True)
    out_path = ARTIFACT_SCRATCH / 'corridor_mason_20pose.jpg'
    sheet.save(out_path, quality=92)
    print(f'Saved 20-pose sheet -> {out_path}')


if __name__ == '__main__':
    main()
