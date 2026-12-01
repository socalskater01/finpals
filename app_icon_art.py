"""FINPALS app icon (1024x1024, opaque) for iOS / the App Store.

A 64x64 pixel-art tank scene scaled up 16x with nearest-neighbour (water in dithered
bands, light rays, bubbles, sand with a little coral), with the title-screen
FINPALS logo (Resources/UI/Brand/FinpalsLogo.png) across the middle.
Writes Assets/Art/AppIcon/AppIcon.png (set as every iOS icon in Player Settings).
"""
import os
import numpy as np
from PIL import Image

N = 64                      # pixel canvas
SCALE = 1024 // N
OUT = "Assets/Art/AppIcon/AppIcon.png"
LOGO = "Assets/Resources/UI/Brand/FinpalsLogo.png"
LOGO_WIDTH = 940             # px of the 1024 icon the logo spans

BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def main():
    img = np.zeros((N, N, 3), np.uint8)
    top, deep = (64, 196, 214), (10, 38, 92)
    bands = 6
    for y in range(N):
        for x in range(N):
            t = y / (N - 1)
            f = t * (bands - 1)
            lo = int(f)
            frac = f - lo
            k = min(bands - 1, lo + (1 if frac > BAYER[y % 4, x % 4] else 0))
            img[y, x] = lerp(top, deep, k / (bands - 1))

    # soft light rays from the surface (lighten diagonal stripes, fading with depth)
    for y in range(N):
        for x in range(N):
            for x0 in (10, 26, 44):
                d = (x - x0) + y * 0.35
                if 0 <= d < 4 and y < 44:
                    a = 0.16 * (1 - y / 44)
                    if a > BAYER[y % 4, x % 4] * 0.2:
                        img[y, x] = lerp(tuple(img[y, x]), (200, 250, 255), a)

    # sand + coral
    sand, sand2 = (232, 196, 128), (204, 162, 100)
    for x in range(N):
        h = 54 + int(round(1.2 * np.sin(x * 0.22) + 0.8 * np.sin(x * 0.53 + 1)))
        for y in range(h, N):
            img[y, x] = sand2 if (x * 7 + y * 3) % 11 == 0 or y == h else sand
    coral = (255, 112, 112)
    coral_dark = (214, 72, 92)
    for (cx, base) in ((8, 54), (55, 55)):
        for y in range(base - 9, base):
            img[y, cx] = coral
        for (dx, y0, y1) in ((-2, base - 7, base - 3), (2, base - 8, base - 4), (-3, base - 6, base - 6), (3, base - 7, base - 7)):
            for y in range(y0, y1 + 1):
                img[y, cx + dx] = coral
        for dx in (-1, 1):
            img[base - 3, cx + dx] = coral_dark
    weed = (60, 170, 110)
    for (wx, base) in ((14, 55), (50, 55)):
        for i, y in enumerate(range(base - 12, base)):
            img[y, wx + (1 if (i // 3) % 2 else 0)] = weed

    # bubbles
    def bubble(cx, cy, r):
        for y in range(cy - r - 1, cy + r + 2):
            for x in range(cx - r - 1, cx + r + 2):
                d = ((x - cx) ** 2 + (y - cy) ** 2) ** 0.5
                if r - 0.5 <= d < r + 0.6:
                    img[y, x] = (220, 250, 255)
        img[cy - r // 2 - (1 if r > 1 else 0), cx - r // 2] = (255, 255, 255)
    bubble(47, 13, 2)
    bubble(52, 7, 1)
    bubble(44, 20, 1)
    bubble(17, 9, 1)

    big = Image.fromarray(img, "RGB").resize((N * SCALE, N * SCALE), Image.NEAREST).convert("RGBA")

    # the title-screen logo, trimmed to its pixels and centred (a touch above middle)
    logo = Image.open(LOGO).convert("RGBA")
    logo = logo.crop(logo.getchannel("A").point(lambda a: 255 if a > 8 else 0).getbbox())
    w = LOGO_WIDTH
    h = round(logo.height * w / logo.width)
    logo = logo.resize((w, h), Image.LANCZOS)
    x, y = (1024 - w) // 2, 470 - h // 2
    shadow = Image.new("RGBA", logo.size, (4, 16, 40, 0))
    shadow.putalpha(logo.getchannel("A").point(lambda a: a * 0.45))
    big.alpha_composite(shadow, (x + 10, y + 14))
    big.alpha_composite(logo, (x, y))
    big = big.convert("RGB")
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    big.save(OUT, optimize=True)
    print("wrote", OUT, big.size, big.mode)


if __name__ == "__main__":
    main()
