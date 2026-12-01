"""
Pixel-art tank art — LANDSCAPE 16:9, pixel-perfect (Assets-PPU 32, ref 480x270).

Layers/pieces:
  background_static.png  480x270            smooth water + sand + SMOOTH rocks + coral
  light_rays_sheet.png   3840x270 (8 fr)    top sun beams, seamless, transparent
  seagrass_sheet.png     512x140  (8 fr)    ONE swaying kelp plant (grows/trims), transparent
  reef_sheet.png         1280x160 (8 fr)    animated colourful coral reef, transparent

Decor sprites (seagrass, reef) are drawn 4x then LANCZOS-downscaled so their edges
read SMOOTH (not blocky) while still mapping ~1:1 to the pixel-perfect render target.
The water gradient is a fine per-row fade (no hard bands).

Requires: Pillow
"""

import math
import os
from PIL import Image, ImageDraw

W, H = 480, 270
FRAMES = 8
OUT = os.path.join("Assets", "Background")
os.makedirs(OUT, exist_ok=True)

CLEAR = (0, 0, 0, 0)
WATER_STOPS = [
    (0.00, (104, 238, 228)), (0.34, (58, 204, 214)),
    (0.62, (40, 156, 202)),  (0.84, (30, 108, 180)), (1.00, (24, 70, 152)),
]
SAND, SAND_D, SAND_HI = (242, 214, 128), (214, 176, 92), (252, 232, 170)
SAND_TOP = 224


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(len(a)))


def water_color(t):
    t = max(0.0, min(1.0, t))
    for i in range(len(WATER_STOPS) - 1):
        t0, c0 = WATER_STOPS[i]; t1, c1 = WATER_STOPS[i + 1]
        if t0 <= t <= t1:
            return lerp(c0, c1, (t - t0) / (t1 - t0))
    return WATER_STOPS[-1][1]


def sand_height(x):
    return SAND_TOP + int(round(4 * math.sin(x * 0.045) + 2 * math.sin(x * 0.13)))


# ----------------------------------------------------------------- smooth rock
def draw_smooth_rock(d, cx, cy, rw, rh):
    """Many concentric, lightening ellipses -> smooth gradient shading."""
    base = (78, 76, 92)
    top = (168, 166, 184)
    steps = 10
    for i in range(steps):
        t = i / (steps - 1)
        # shrink toward the upper-left for a lit top
        w = rw * (1 - 0.06 * i)
        h = rh * (1 - 0.06 * i)
        ox = -i * (rw * 0.045)
        oy = -i * (rh * 0.06)
        d.ellipse([cx - w + ox, cy - h + oy, cx + w + ox, cy + h + oy],
                  fill=lerp(base, top, t * t))


def draw_coral(d, x, base_y, main, hi, h):
    d.line([x, base_y, x, base_y - h], fill=main, width=3)
    for i, dy in enumerate(range(h - 4, 3, -6)):
        sgn = -1 if i % 2 == 0 else 1
        bx = x + sgn * (4 + i)
        by = base_y - dy
        d.line([x, by, bx, by - 7], fill=main, width=3)
        d.ellipse([bx - 2, by - 9, bx + 2, by - 5], fill=hi)
    d.ellipse([x - 2, base_y - h - 2, x + 2, base_y - h + 2], fill=hi)


def build_static():
    img = Image.new("RGBA", (W, H), (0, 0, 0, 255))
    px = img.load()
    for y in range(H):
        c = water_color(y / float(SAND_TOP))
        for x in range(W):
            px[x, y] = (c[0], c[1], c[2], 255)

    d = ImageDraw.Draw(img)
    for x in range(W):
        top = sand_height(x)
        d.line([x, top, x, H], fill=SAND + (255,))
        d.point((x, top), fill=SAND_HI)
        if (x * 7) % 13 == 0:
            gy = top + 6 + (x * 3) % max(1, (H - top - 6))
            d.point((x, gy), fill=SAND_D)

    # smooth rocks in the corners; small coral accents (no seaweed — that's a prefab now)
    draw_smooth_rock(d, 40, SAND_TOP + 26, 30, 15)
    draw_smooth_rock(d, 74, SAND_TOP + 34, 18, 9)
    draw_smooth_rock(d, 442, SAND_TOP + 28, 34, 17)
    draw_smooth_rock(d, 470, SAND_TOP + 16, 15, 9)
    draw_coral(d, 110, SAND_TOP + 8, (255, 104, 152), (255, 170, 200), 26)
    draw_coral(d, 380, SAND_TOP + 8, (255, 150, 56), (255, 198, 128), 24)
    return img


# ----------------------------------------------------------------- light rays
def build_rays():
    SPACING, SLANT, BEAM_W, BASE_A, BOTTOM = 96, 0.5, 22, 96, 235
    frames = []
    for f in range(FRAMES):
        img = Image.new("RGBA", (W, H), CLEAR); px = img.load()
        shimmer = 0.72 + 0.28 * math.sin(2 * math.pi * f / FRAMES)
        offset = (f / FRAMES) * SPACING
        k = -2
        while k * SPACING < W + SPACING * 2:
            base = k * SPACING + offset
            for y in range(BOTTOM):
                a = int(BASE_A * (1.0 - y / BOTTOM) * shimmer)
                cx = base + y * SLANT
                for dx in range(BEAM_W):
                    edge = 1.0 - abs(dx - BEAM_W / 2) / (BEAM_W / 2)
                    x = int(cx) + dx
                    if 0 <= x < W and a > 0:
                        r, g, b, oa = px[x, y]; fa = int(a * edge) / 255.0
                        px[x, y] = (int(r + (255 - r) * fa), int(g + (248 - g) * fa),
                                    int(b + (214 - b) * fa), min(255, oa + int(a * edge)))
            k += 1
        frames.append(img)
    return frames


# ----------------------------------------------------------------- seagrass (1 plant)
SG_W, SG_H, SS = 64, 140, 4  # frame size + supersample


def build_seagrass():
    frames = []
    base_greens = [(26, 120, 60), (52, 180, 92), (120, 232, 150)]  # base->tip
    blades = [(-8, 128, 0.0), (0, 140, 0.6), (9, 120, 1.2), (-3, 108, 1.8)]  # dx0, height, phase
    for f in range(FRAMES):
        big = Image.new("RGBA", (SG_W * SS, SG_H * SS), CLEAR)
        d = ImageDraw.Draw(big)
        phase = 2 * math.pi * f / FRAMES
        rootx = (SG_W // 2) * SS
        for dx0, blade_h, ph in blades:
            pts_l, pts_r = [], []
            for seg in range(int(blade_h)):
                t = seg / blade_h
                y = (SG_H - 2) * SS - seg * SS
                sway = (14 * t * math.sin(phase + ph + t * 2.0)) * SS
                bx = rootx + dx0 * SS + sway
                wdt = max(1, (5.5 * (1 - t) + 1.2)) * SS  # taper to tip
                pts_l.append((bx - wdt, y)); pts_r.append((bx + wdt, y))
            poly = pts_l + pts_r[::-1]
            col = lerp(base_greens[0], base_greens[1], 0.5)
            d.polygon(poly, fill=col)
            # brighter center vein
            for i in range(len(pts_l)):
                t = i / len(pts_l)
                y = pts_l[i][1]; cx = (pts_l[i][0] + pts_r[i][0]) / 2
                d.line([cx - 1 * SS, y, cx + 1 * SS, y], fill=lerp(base_greens[1], base_greens[2], t))
        frames.append(big.resize((SG_W, SG_H), Image.LANCZOS))
    return frames


# ----------------------------------------------------------------- reef (animated)
RF_W, RF_H, RS = 160, 160, 4


def build_reef():
    frames = []
    for f in range(FRAMES):
        big = Image.new("RGBA", (RF_W * RS, RF_H * RS), CLEAR)
        d = ImageDraw.Draw(big)
        phase = 2 * math.pi * f / FRAMES
        base_y = (RF_H - 6) * RS

        def rock(cx, cy, rw, rh, c0, c1):
            for i in range(9):
                t = i / 8.0
                d.ellipse([cx - rw * (1 - 0.05 * i), cy - rh * (1 - 0.05 * i) - i * rh * 0.05,
                           cx + rw * (1 - 0.05 * i), cy + rh * (1 - 0.05 * i) - i * rh * 0.05],
                          fill=lerp(c0, c1, t * t))

        # base mound
        rock(80 * RS, base_y, 74 * RS, 30 * RS, (70, 66, 84), (120, 116, 140))
        rock(40 * RS, base_y, 34 * RS, 20 * RS, (74, 70, 90), (130, 126, 150))
        rock(122 * RS, base_y, 40 * RS, 22 * RS, (74, 70, 90), (130, 126, 150))

        # brain corals (round)
        for cx, cy, r, c0, c1 in [(52, base_y - 8 * RS, 16 * RS, (150, 96, 210), (206, 168, 244)),
                                  (108, base_y - 6 * RS, 14 * RS, (90, 150, 220), (170, 210, 245))]:
            for i in range(8):
                t = i / 7.0
                d.ellipse([cx - r * (1 - 0.06 * i), cy - r * (1 - 0.06 * i),
                           cx + r * (1 - 0.06 * i), cy + r * (1 - 0.06 * i)], fill=lerp(c0, c1, t))

        # staghorn coral branches
        def branch(x0, main, hi, hgt):
            for i, dy in enumerate(range(hgt - 6 * RS, 3 * RS, -9 * RS)):
                sgn = -1 if i % 2 == 0 else 1
                by = base_y - dy
                bx = x0 + sgn * (6 + i * 4) * RS
                d.line([x0, by, bx, by - 10 * RS], fill=main, width=4 * RS)
                d.ellipse([bx - 4 * RS, by - 14 * RS, bx + 4 * RS, by - 6 * RS], fill=hi)
            d.line([x0, base_y, x0, base_y - hgt], fill=main, width=5 * RS)
        branch(24 * RS, (255, 120, 70), (255, 186, 120), 60 * RS)
        branch(140 * RS, (255, 96, 150), (255, 172, 200), 54 * RS)

        # swaying anemone tentacles (the animated bit)
        def anemone(cx, tint, tip, n, hgt):
            for j in range(n):
                a = (j / (n - 1) - 0.5)
                sway = 10 * RS * math.sin(phase + j * 0.7)
                tx = cx + a * 24 * RS + sway
                ty = base_y - hgt - abs(a) * 10 * RS
                d.line([cx + a * 12 * RS, base_y - 6 * RS, tx, ty], fill=tint, width=3 * RS)
                d.ellipse([tx - 3 * RS, ty - 3 * RS, tx + 3 * RS, ty + 3 * RS], fill=tip)
        anemone(80 * RS, (255, 96, 150), (255, 200, 220), 9, 46 * RS)
        anemone(112 * RS, (90, 220, 210), (180, 245, 240), 7, 38 * RS)

        frames.append(big.resize((RF_W, RF_H), Image.LANCZOS))
    return frames


# ----------------------------------------------------------------- io
def hsheet(frames):
    fw, fh = frames[0].size
    s = Image.new("RGBA", (fw * len(frames), fh), CLEAR)
    for i, fr in enumerate(frames):
        s.paste(fr, (i * fw, 0))
    return s


def main():
    build_static().save(os.path.join(OUT, "background_static.png"))
    hsheet(build_rays()).save(os.path.join(OUT, "light_rays_sheet.png"))
    sg = build_seagrass(); hsheet(sg).save(os.path.join(OUT, "seagrass_sheet.png"))
    rf = build_reef();     hsheet(rf).save(os.path.join(OUT, "reef_sheet.png"))

    # remove the pieces we no longer use
    for old in ["seaweed_sheet.png", "bubble_sheet.png"]:
        for ext in ("", ".meta"):
            p = os.path.join(OUT, old + ext)
            if os.path.exists(p):
                os.remove(p)

    # previews next to script
    st = Image.open(os.path.join(OUT, "background_static.png")).convert("RGBA")
    prev = st.copy()
    prev.alpha_composite(rf[2], (150, SAND_TOP - 150))
    prev.alpha_composite(sg[2], (60, SAND_TOP - 130))
    prev.alpha_composite(sg[5], (300, SAND_TOP - 120))
    prev.convert("RGB").resize((W * 2, H * 2), Image.NEAREST).save("bg_composite_preview.png")
    # animated decor preview
    comp = []
    for f in range(FRAMES):
        c = st.copy()
        c.alpha_composite(rf[f], (150, SAND_TOP - 150))
        c.alpha_composite(sg[f], (60, SAND_TOP - 130))
        comp.append(c.resize((W * 2, H * 2), Image.NEAREST).convert("P"))
    comp[0].save("background_preview.gif", save_all=True, append_images=comp[1:],
                 duration=125, loop=0, disposal=2)
    print("Wrote static + rays + seagrass_sheet + reef_sheet; removed seaweed/bubble.")


if __name__ == "__main__":
    main()
