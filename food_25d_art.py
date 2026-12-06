"""2.5D fish food (Assets/Resources/Food): pellets shaded as little balls, flakes that tumble in 3D.

    python food_25d_art.py

 - pellet_0 (5x5) / pellet_1 (6x5 oval): ball shading - white-gold catch-light top-left, light side,
   shadowed lower right, warm reflected light at the bottom edge
 - flake_<colour>_0..3 (6x5): a 4-frame tumble - lit top face (with its thickness edge showing),
   tilted, edge-on (a thin bright sliver), turned over (darker underside, lit rim).
   FoodPellet plays them while sinking and shows frame 0 once it lands.
 - crumb_0..2 (2x2): lit corner + shadow corner
32 PPU like the rest of the tank; the plop splash frames are untouched.
"""
from PIL import Image

OUT = "Assets/Resources/Food/"

# o outline, e thickness edge, s shadow, r reflected light, m mid, l light, h highlight, w specular
PELLET = dict(o=(84, 42, 22), e=(118, 60, 28), s=(140, 72, 32), r=(176, 98, 44), m=(196, 112, 44),
              l=(230, 150, 70), h=(250, 196, 120), w=(255, 240, 205))
FLAKES = {
    "red": dict(o=(100, 26, 26), e=(132, 36, 30), s=(164, 42, 34), r=(196, 70, 52), m=(214, 66, 52),
                l=(244, 118, 88), h=(255, 168, 136), w=(255, 228, 212)),
    "yellow": dict(o=(110, 84, 22), e=(150, 118, 30), s=(184, 146, 40), r=(214, 178, 62), m=(234, 194, 58),
                   l=(250, 222, 110), h=(255, 240, 168), w=(255, 252, 226)),
    "green": dict(o=(34, 74, 32), e=(52, 102, 42), s=(70, 128, 50), r=(104, 160, 70), m=(98, 168, 64),
                  l=(146, 204, 96), h=(196, 232, 146), w=(236, 252, 214)),
}

PELLET_0 = [
    ".ooo.",
    "owlmo",
    "olmso",
    "omsro",
    ".ooo.",
]
PELLET_1 = [
    ".oooo.",
    "owhlmo",
    "olmmso",
    "omssro",
    ".oooo.",
]
FLAKE = [
    [   # 0: top face lit, thickness edge along the front (also the resting look)
        ".ooo..",
        "owhlmo",
        "olmmso",
        "oeeeeo",
        ".oooo.",
    ],
    [   # 1: tilting away - face foreshortened, more edge
        "......",
        ".oooo.",
        "ohlmso",
        "oeeeeo",
        ".oooo.",
    ],
    [   # 2: edge-on - a thin bright sliver
        "......",
        "......",
        "oowhlo",
        ".oooo.",
        "......",
    ],
    [   # 3: turned over - darker underside, light catching the top rim
        "......",
        ".oooo.",
        "olssso",
        "oessro",
        ".oooo.",
    ],
]
CRUMBS = [["lm", "ms"], ["hl", "sm"], ["ml", "so"]]


def draw(rows, pal, path):
    h, w = len(rows), len(rows[0])
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch != ".":
                im.putpixel((x, y), pal[ch] + (255,))
    im.save(OUT + path)


def main():
    draw(PELLET_0, PELLET, "pellet_0.png")
    draw(PELLET_1, PELLET, "pellet_1.png")
    for name, pal in FLAKES.items():
        for i, rows in enumerate(FLAKE):
            draw(rows, pal, f"flake_{name}_{i}.png")
    for i, rows in enumerate(CRUMBS):
        draw(rows, PELLET, f"crumb_{i}.png")
    print("wrote food sprites to", OUT)


if __name__ == "__main__":
    main()
