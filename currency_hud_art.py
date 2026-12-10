"""Currency icons: the round pearl everywhere + HUD icons for CurrencyCounterUI: the shop shell/pearl with a black pixel outline.
The pearl is a round pearl painted on the shell's grid. Shell: 2-texel outline, shown at 2 screen px per texel. Both 2-texel outline, 2 screen px per texel."""
from PIL import Image
INK = (3, 7, 27, 255)

def outlined(src, r):
    w, h = src.size
    out = Image.new("RGBA", (w + 2 * r, h + 2 * r), (0, 0, 0, 0))
    a = src.split()[3].point(lambda v: 255 if v > 40 else 0)
    ink = Image.new("RGBA", src.size, INK)
    for dx in range(-r, r + 1):
        for dy in range(-r, r + 1):
            if abs(dx) + abs(dy) <= r + 1:
                out.paste(ink, (r + dx, r + dy), a)
    out.alpha_composite(src, (r, r))
    return out

shell = Image.open("Assets/Resources/UI/shell.png").convert("RGBA")
outlined(shell, 2).save("Assets/Resources/UI/shell_hud.png")

# THE pearl: a round pearl painted on a 2-texel grid (a little rough, not machine-perfect) (banded, no anti-aliasing), lit from the top-left.
# Used for the shop/price pearl (UI/pearl.png), the gift pearl and the outlined counter pearl.
SHADOW, SOFT, RIM, BASE = (153, 136, 190), (212, 214, 252), (194, 181, 231), (244, 230, 239)
CREAM, WHITE, CYAN = (255, 250, 237), (255, 255, 255), (167, 233, 237)

def round_pearl(d, canvas=None, g=2):
    # painted on a g-texel grid then blown up: a slightly rough, hand-pixelled circle
    cw, ch = canvas or (d, d)
    big = (cw, ch); d, cw, ch = d // g, cw // g, ch // g
    im = Image.new("RGBA", (cw, ch), (0, 0, 0, 0)); px = im.load()
    cx, cy, R = cw / 2, ch / 2, d / 2
    for y in range(ch):
        for x in range(cw):
            u, v = (x + .5 - cx) / R, (y + .5 - cy) / R
            r2 = u * u + v * v
            if r2 > 1.0: continue
            dd = u * .62 + v * .78
            col = (SHADOW if dd > .52 and r2 > .4 else SOFT if dd > .3 and r2 > .34
                   else RIM if r2 > .74 else BASE)
            if (u + .3) ** 2 + (v + .34) ** 2 < .09: col = CREAM
            if (u + .38) ** 2 + (v + .42) ** 2 < .016: col = WHITE
            if u < -.5 and r2 > .7 and abs(v + .05) < .38: col = CYAN
            px[x, y] = col + (255,)
    return im.resize(big, Image.NEAREST)

round_pearl(28, (36, 32)).save("Assets/Resources/UI/pearl.png")        # same canvas as before: layouts unchanged
round_pearl(14, (20, 20)).save("Assets/Art/Gift/pearl.png")
outlined(round_pearl(44), 2).save("Assets/Resources/UI/pearl_hud.png")
for n in ("shell_hud", "pearl_hud", "pearl"):
    print(n, Image.open(f"Assets/Resources/UI/{n}.png").size)
