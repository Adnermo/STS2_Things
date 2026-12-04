import os
import math
import numpy as np
from PIL import Image, ImageDraw

ROOT = r"d:\Things\Things-Workspace\STS2_Things"
SRC_DIR = os.path.join(ROOT, "source_assets", "monsters", "coalbelly_furnace")
os.makedirs(SRC_DIR, exist_ok=True)

W, H = 1920, 1080
VP_X, VP_Y = 960.0, 375.0
FOCAL = 920.0
CAM_Y = 1.68

def proj(X: float, Y: float, Z: float) -> tuple[float, float]:
    return (VP_X + FOCAL * X / Z, VP_Y + FOCAL * (CAM_Y - Y) / Z)

# True full-carriage-width bulkhead sitting perpendicular to track!
# Back-left corner touches right near ruined carriage rear floor edge (y ≈ 568);
# Near-front corner touches right at foreground burgundy carpet edge (y ≈ 865)!
X_WALL = 2.28
X_RIGHT = 6.20
Z_BACK = 8.00    # y_floor = 568.2 (back wood plank rail behind carpet!)
Z_FRONT = 3.16   # y_floor = 864.1 (front edge of burgundy carpet!)
Z_MID = 0.5 * (Z_BACK + Z_FRONT)
HALF_SPAN = 0.5 * (Z_BACK - Z_FRONT)
WALL_STRAIGHT_H = 1.62
ARCH_RADIUS_Y = 1.24  # Total height = 2.86

p_bl = proj(X_WALL, 0, Z_BACK)
p_fl = proj(X_WALL, 0, Z_FRONT)
print("Back-left floor corner :", tuple(round(v, 1) for v in p_bl))
print("Front-left floor corner:", tuple(round(v, 1) for v in p_fl))
print(f"Front floor slope angle: {math.degrees(math.atan2(p_fl[1]-p_bl[1], p_fl[0]-p_bl[0])):.1f} deg down-right")

def make_arch_3d(x_val: float, steps: int = 40):
    pts = [(x_val, 0.0, Z_BACK), (x_val, WALL_STRAIGHT_H, Z_BACK)]
    for i in range(1, steps):
        th = math.pi * (1.0 - i / float(steps))
        z = Z_MID - HALF_SPAN * math.cos(th)
        y = WALL_STRAIGHT_H + ARCH_RADIUS_Y * math.sin(th)
        pts.append((x_val, y, z))
    pts += [(x_val, WALL_STRAIGHT_H, Z_FRONT), (x_val, 0.0, Z_FRONT)]
    return pts

def draw_boiler_cage(d: ImageDraw.ImageDraw, ox=0.0, oy=0.0, draw_wire=False):
    def P(x, y, z):
        sx, sy = proj(x, y, z)
        return (sx + ox, sy + oy)

    # Exact projected arch & highest tangent ridge point in perspective
    front_3d = make_arch_3d(X_WALL)
    front_2d = [P(*pt) for pt in front_3d]
    top_i = min(range(len(front_2d)), key=lambda i: front_2d[i][1])
    top_pt = front_3d[top_i]  # Highest screen tangent on the cylinder!

    # Top chimney stack (right along barrel crown) & brass whistle (left-center) — clearly separated!
    st_poly = [P(X_WALL + 1.05, 2.78, Z_MID), P(X_WALL + 1.48, 2.78, Z_MID),
               P(X_WALL + 1.56, 3.38, Z_MID), P(X_WALL + 0.97, 3.38, Z_MID)]
    wh_poly = [P(X_WALL + 0.35, 2.78, Z_MID - 0.15), P(X_WALL + 0.49, 2.78, Z_MID - 0.15),
               P(X_WALL + 0.49, 3.32, Z_MID - 0.15), P(X_WALL + 0.35, 3.32, Z_MID - 0.15)]
    d.polygon(st_poly, fill=(36, 38, 44), outline=(18, 18, 22))
    d.polygon(wh_poly, fill=(176, 138, 68), outline=(88, 64, 28))

    # Horizontal 0-deg cylindrical barrel hull extending dead straight right off x = 1920!
    barrel_poly = [
        P(X_WALL, top_pt[1], top_pt[2]),
        P(X_RIGHT, top_pt[1], top_pt[2]),
        P(X_RIGHT, 0.0, Z_FRONT),
        P(X_WALL, 0.0, Z_FRONT),
    ]
    d.polygon(barrel_poly, fill=(52, 54, 60), outline=(22, 22, 26))
    # Subtle darker lower cylinder band (flat 0 deg horizontal!)
    d.polygon([P(X_WALL, 0.0, Z_FRONT), P(X_RIGHT, 0.0, Z_FRONT),
               P(X_RIGHT, 0.22, Z_FRONT), P(X_WALL, 0.22, Z_FRONT)], fill=(34, 35, 40))
    # Strictly parallel vertical-to-arched brass boiler straps at X_WALL + 0.20, X_WALL + 0.96
    for dx_ring in (0.16, 0.92):
        r3 = make_arch_3d(X_WALL + dx_ring)[top_i:]
        r2 = [P(*pt) for pt in r3]
        d.line(r2, fill=(172, 134, 66), width=14)

    # Side glowing vertical heat vents on dead-horizontal barrel side (strictly horizontal top & bottom!)
    vx0, vx1 = X_WALL + 0.34, X_WALL + 0.78
    d.polygon([P(vx0, 0.92, Z_FRONT), P(vx1, 0.92, Z_FRONT),
               P(vx1, 1.38, Z_FRONT), P(vx0, 1.38, Z_FRONT)], fill=(232, 126, 38), outline=(28, 26, 28))
    for k in range(1, 5):
        vx = vx0 + (vx1 - vx0) * k / 5.0
        d.line([P(vx, 0.92, Z_FRONT), P(vx, 1.38, Z_FRONT)], fill=(32, 30, 32), width=4)

    # Side pleated walnut-leather & brass accordion bellows (strictly horizontal bottom & top!)
    bx0, bx1 = X_WALL + 0.26, X_WALL + 0.84
    d.polygon([P(bx0, 0.22, Z_FRONT), P(bx1, 0.22, Z_FRONT),
               P(bx1, 0.74, Z_FRONT), P(bx0, 0.74, Z_FRONT)], fill=(86, 56, 38), outline=(146, 114, 58))
    for k in range(1, 7):
        bx = bx0 + (bx1 - bx0) * k / 7.0
        d.line([P(bx, 0.24, Z_FRONT), P(bx, 0.72, Z_FRONT)], fill=(48, 30, 20), width=3)

    # Front arched bulkhead plate lying strictly in X = X_WALL (1-point plane!)
    d.polygon(front_2d, fill=(40, 42, 48))
    d.line(front_2d + [front_2d[0]], fill=(176, 138, 68), width=13)
    # Horizontal perspective seam line on front face
    d.line([P(X_WALL, 1.56, Z_BACK), P(X_WALL, 1.56, Z_FRONT)], fill=(64, 66, 74), width=3)

    # Giant arched 5-bar firebox grate maw in exact X = X_WALL plane
    z_d0, z_d1 = Z_MID + 1.25, Z_MID - 1.05
    z_dm = 0.5 * (z_d0 + z_d1)
    dz_h = 0.5 * (z_d0 - z_d1)
    door_3d = [(X_WALL, 0.36, z_d0), (X_WALL, 1.04, z_d0)]
    for i in range(1, 24):
        th = math.pi * (1.0 - i / 24.0)
        door_3d.append((X_WALL, 1.04 + 0.46 * math.sin(th), z_dm - dz_h * math.cos(th)))
    door_3d += [(X_WALL, 1.04, z_d1), (X_WALL, 0.36, z_d1)]
    door_2d = [P(*pt) for pt in door_3d]
    d.polygon(door_2d, fill=(236, 116, 32))
    d.line(door_2d + [door_2d[0]], fill=(28, 28, 32), width=11)
    for f in (0.20, 0.40, 0.60, 0.80):
        zb = z_d0 * (1 - f) + z_d1 * f
        u = (zb - z_dm) / dz_h
        yt = 1.04 + 0.46 * math.sqrt(max(0.0, 1.0 - u * u))
        d.line([P(X_WALL, 0.36, zb), P(X_WALL, yt, zb)], fill=(30, 30, 34), width=7)

    # Glowing ash-pan tray tucked below firebox along exact diagonal slope!
    ash_2d = [P(X_WALL, 0.11, z_d0 - 0.10), P(X_WALL, 0.28, z_d0 - 0.10),
              P(X_WALL, 0.28, z_d1 + 0.10), P(X_WALL, 0.11, z_d1 + 0.10)]
    d.polygon(ash_2d, fill=(224, 108, 28), outline=(28, 26, 28))

    # ASYMMETRIC fittings in exact X = X_WALL plane (ZERO face illusion!):
    # 1. Big foreshortened elliptical needle-free Pressure Gauge HIGH-RIGHT (near side!)
    gz, gy, gr_z, gr_y = Z_MID - 0.92, 2.08, 0.44, 0.29
    g_pts = [P(X_WALL, gy + gr_y * math.sin(a), gz - gr_z * math.cos(a)) for a in np.linspace(0, 2 * math.pi, 32)]
    d.polygon(g_pts, fill=(228, 214, 178))
    d.line(g_pts, fill=(168, 132, 62), width=7)
    # Small auxiliary dial tucked below-right of main gauge (matches locomotive_interior.png!)
    g2z, g2y = Z_MID - 1.18, 1.66
    g2_pts = [P(X_WALL, g2y + 0.13 * math.sin(a), g2z - 0.20 * math.cos(a)) for a in np.linspace(0, 2 * math.pi, 20)]
    d.polygon(g2_pts, fill=(214, 200, 166))
    d.line(g2_pts, fill=(156, 122, 58), width=4)

    # Upper-left clean separate valve wheel (no weird zigzag line!) + brass steam nozzle cylinder
    wz, wy = Z_MID + 1.08, 1.78
    w_pts = [P(X_WALL, wy + 0.20 * math.sin(a), wz - 0.30 * math.cos(a)) for a in np.linspace(0, 2 * math.pi, 20)]
    d.line(w_pts, fill=(176, 138, 68), width=6)
    # Single clean brass steam exhaust pipe protruding straight LEFT (-X) from upper-left face
    d.polygon([P(X_WALL, 2.18, Z_MID + 0.85), P(X_WALL - 0.42, 2.24, Z_MID + 0.85),
               P(X_WALL - 0.42, 2.38, Z_MID + 0.85), P(X_WALL, 2.32, Z_MID + 0.85)], fill=(172, 134, 64), outline=(86, 62, 26))

    if draw_wire:
        for zt in (Z_BACK, Z_FRONT):
            d.line([(VP_X + ox, VP_Y + oy), P(X_WALL, 0.0, zt)], fill=(90, 255, 180), width=2)
        d.line([(0, VP_Y + oy), (W, VP_Y + oy)], fill=(255, 110, 140), width=1)
        d.ellipse([VP_X + ox - 6, VP_Y + oy - 6, VP_X + ox + 6, VP_Y + oy + 6], fill=(255, 80, 120))

# Save clean 900x900 (1:1) white-bg cage cropped strictly to x = 1090..1990 (right barrel meets right edge at x=900!)
CROP_X, CROP_Y, CROP_W, CROP_H = 1090, 50, 900, 900
cage = Image.new("RGB", (CROP_W, CROP_H), (255, 255, 255))
draw_boiler_cage(ImageDraw.Draw(cage), ox=-CROP_X, oy=-CROP_Y, draw_wire=False)
cage.save(os.path.join(SRC_DIR, "blueprint_1pt_cage_white.png"))

# Also save exact in-scene verification image
def load_16x9(rel):
    im = Image.open(os.path.join(ROOT, rel)).convert("RGBA")
    rw, rh = im.size
    cw = int(round(rh * (16.0 / 9.0)))
    x0 = (rw - cw) // 2
    return im.crop((x0, 0, x0 + cw, rh)).resize((W, H), Image.Resampling.LANCZOS)

ruin = load_16x9(r"images\rooms\journey_train\journey_train_ruined_interior.png")
scene = Image.new("RGB", (W, H), (120, 158, 146))
loco_car = Image.open(os.path.join(ROOT, r"images\rooms\journey_train\journey_train_parallel_car_locomotive.png")).convert("RGBA")
scene.paste(loco_car.resize((int(round(loco_car.width * 440 / loco_car.height)), 440), Image.Resampling.LANCZOS), (240, 200),
            loco_car.resize((int(round(loco_car.width * 440 / loco_car.height)), 440), Image.Resampling.LANCZOS))
scene.paste(ruin, (0, 0), ruin)
draw_boiler_cage(ImageDraw.Draw(scene), ox=0, oy=0, draw_wire=True)
scene.save(os.path.join(SRC_DIR, "blueprint_1pt_in_scene.jpg"), quality=90)
print("OK saved updated blueprint_1pt_cage_white.png (900x900) and blueprint_1pt_in_scene.jpg")
