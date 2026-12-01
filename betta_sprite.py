"""
Generate a 32x32 pixel-art black betta fish with a 4-frame swim animation.

Outputs (written next to this script):
  - betta_spritesheet.png   : 128x32 sheet, 4 frames laid out horizontally
  - betta_frame_0.png ...   : the 4 individual 32x32 frames
  - betta_preview.gif       : 8x-scaled animated preview of the swim cycle

The fish faces LEFT. Across the 4 frames its large flowing tail and fins
ripple and its body bobs slightly, so it reads as swimming in place.

Requires: Pillow  ->  pip install Pillow
"""

from PIL import Image

SIZE = 32
FRAMES = 4

# --- palette ------------------------------------------------------------
TRANSPARENT = (0, 0, 0, 0)
BODY_DARK   = (16, 16, 20, 255)    # deep near-black body
BODY_MID    = (44, 42, 58, 255)    # body sheen (bettas are iridescent)
FIN_DARK    = (26, 18, 40, 255)    # dark purple-black fins
FIN_MID     = (66, 44, 92, 255)    # fin highlight
EYE_WHITE   = (232, 232, 238, 255) # eye
EYE_PUPIL   = (8, 8, 10, 255)      # pupil
OUTLINE     = (4, 4, 6, 255)       # near-black outline

CMAP = {
    ".": TRANSPARENT,
    "#": OUTLINE,
    "B": BODY_DARK,
    "b": BODY_MID,
    "F": FIN_DARK,
    "f": FIN_MID,
    "E": EYE_WHITE,
    "P": EYE_PUPIL,
}


def blank():
    return [["."] * SIZE for _ in range(SIZE)]


def span(grid, y, x0, x1, ch):
    """Fill grid row y from x0..x1 inclusive with ch (bounds-checked)."""
    if not (0 <= y < SIZE):
        return
    for x in range(max(0, x0), min(SIZE - 1, x1) + 1):
        grid[y][x] = ch


def put(grid, y, x, ch):
    if 0 <= y < SIZE and 0 <= x < SIZE:
        grid[y][x] = ch


def draw_body(grid):
    """Solid rounded betta body, facing left. Center row = 16."""
    # (row, x_start, x_end) outline+fill spans forming a fat teardrop.
    body_rows = {
        12: (9, 13),
        13: (7, 14),
        14: (6, 15),
        15: (5, 15),
        16: (4, 15),   # nose/mouth at far left
        17: (5, 15),
        18: (6, 15),
        19: (7, 14),
        20: (9, 13),
    }
    for y, (x0, x1) in body_rows.items():
        span(grid, y, x0, x1, "B")

    # Outline the silhouette a touch on the top/bottom edges.
    put(grid, 11, 10, "#"); put(grid, 11, 11, "#"); put(grid, 11, 12, "#")
    put(grid, 21, 10, "#"); put(grid, 21, 11, "#"); put(grid, 21, 12, "#")

    # Iridescent sheen along the upper body.
    span(grid, 14, 8, 11, "b")
    put(grid, 15, 9, "b"); put(grid, 15, 10, "b")

    # Eye near the head (left).
    put(grid, 16, 6, "E"); put(grid, 16, 7, "E")
    put(grid, 16, 6, "P")
    put(grid, 15, 7, "E")


def draw_tail(grid, spread):
    """
    Big flowing fan tail on the right of the body.
    spread=True -> wide open fan;  spread=False -> swept/narrower.
    """
    if spread:
        tail_rows = {
            12: (16, 22),
            13: (16, 26),
            14: (15, 28),
            15: (15, 29),
            16: (15, 30),
            17: (15, 29),
            18: (15, 28),
            19: (16, 26),
            20: (16, 22),
        }
    else:
        tail_rows = {
            13: (16, 20),
            14: (16, 24),
            15: (15, 27),
            16: (15, 29),
            17: (15, 27),
            18: (16, 24),
            19: (16, 20),
        }
    for y, (x0, x1) in tail_rows.items():
        span(grid, y, x0, x1, "F")

    # Sheen streaks + ragged flowing edge (bettas have translucent fin rays).
    for y, (x0, x1) in tail_rows.items():
        put(grid, y, x1, "f")
        put(grid, y, (x0 + x1) // 2, "f")


def draw_fins(grid, flare):
    """Dorsal (top) and anal (bottom) fins that flare on some frames."""
    if flare:
        # Tall dorsal fin.
        span(grid, 9, 9, 13, "F")
        span(grid, 10, 8, 14, "F")
        span(grid, 11, 9, 13, "f")
        # Full anal fin below.
        span(grid, 22, 8, 14, "F")
        span(grid, 23, 9, 13, "F")
        span(grid, 21, 9, 13, "f")
    else:
        # Relaxed, closer to the body.
        span(grid, 10, 10, 13, "F")
        span(grid, 11, 10, 13, "f")
        span(grid, 21, 10, 13, "f")
        span(grid, 22, 10, 13, "F")

    # Small pectoral fin near the head/belly.
    put(grid, 18, 7, "f"); put(grid, 19, 7, "F"); put(grid, 19, 8, "F")


def build_frame(index):
    grid = blank()

    # 4-frame cycle: tail alternates spread/swept, fins flare on 1 & 3,
    # body bobs vertically for a gentle swim.
    spread = index in (0, 2)
    flare = index in (1, 3)
    bob = [0, -1, 0, 1][index]  # vertical bob in pixels

    draw_fins(grid, flare)
    draw_body(grid)
    draw_tail(grid, spread)

    # Apply vertical bob to the whole sprite.
    if bob != 0:
        rows = ["".join(r) for r in grid]
        if bob < 0:
            b = -bob
            rows = rows[b:] + ["." * SIZE] * b
        else:
            rows = ["." * SIZE] * bob + rows[:-bob]
        grid = [list(r) for r in rows]

    # Rasterize.
    img = Image.new("RGBA", (SIZE, SIZE), TRANSPARENT)
    px = img.load()
    for y in range(SIZE):
        for x in range(SIZE):
            px[x, y] = CMAP[grid[y][x]]
    return img


def main():
    frames = [build_frame(i) for i in range(FRAMES)]

    for i, frame in enumerate(frames):
        frame.save(f"betta_frame_{i}.png")

    sheet = Image.new("RGBA", (SIZE * FRAMES, SIZE), TRANSPARENT)
    for i, frame in enumerate(frames):
        sheet.paste(frame, (i * SIZE, 0))
    sheet.save("betta_spritesheet.png")

    # Scaled animated preview (nearest-neighbor keeps it crisp).
    big = [f.resize((SIZE * 8, SIZE * 8), Image.NEAREST) for f in frames]
    bg = Image.new("RGBA", big[0].size, (245, 245, 250, 255))
    composited = [Image.alpha_composite(bg, f).convert("P") for f in big]
    composited[0].save(
        "betta_preview.gif",
        save_all=True,
        append_images=composited[1:],
        duration=200,
        loop=0,
        disposal=2,
    )

    print("Wrote betta_spritesheet.png, betta_frame_0..3.png, betta_preview.gif")


if __name__ == "__main__":
    main()
