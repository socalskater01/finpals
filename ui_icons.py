"""Generate the pixel-art UI icons for the fish card / roster (9x9 unless noted).

    python ui_icons.py      -> Assets/Resources/UI/*.png

Icons that are drawn in WHITE (stage fish, lock) are tinted at runtime by the UI.
"""
import os
from PIL import Image

OUT = "Assets/Resources/UI/"
os.makedirs(OUT, exist_ok=True)


def save(name, rows, pal):
    h = len(rows); w = len(rows[0])
    assert all(len(r) == w for r in rows), name
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    for y, r in enumerate(rows):
        for x, c in enumerate(r):
            if c != ".":
                im.putpixel((x, y), pal[c])
    im.save(OUT + name + ".png")


K = (24, 34, 44, 255)          # dark icon outline
W = (255, 255, 255, 255)

# ---- needs ------------------------------------------------------------------------
save("need_food", [
    ".........",
    "...kkk...",
    "..kohok..",
    ".kohhook.",
    ".koooook.",
    ".kooooxk.",
    "..kooxk..",
    "...kkk...",
    ".........",
], {"k": (92, 48, 24, 255), "o": (238, 150, 64, 255), "h": (255, 214, 140, 255), "x": (190, 100, 40, 255)})

save("need_energy", [
    "....kkkk.",
    "...kyyk..",
    "..kyyk...",
    ".kyyyykk.",
    ".kkkyyk..",
    "...kyk...",
    "..kyk....",
    "..kk.....",
    ".........",
], {"k": (96, 80, 20, 255), "y": (250, 222, 84, 255)})

save("need_stress", [
    ".........",
    "...r.....",
    "..rr.....",
    "..r.r....",
    "rr..r..rr",
    "....r.r..",
    ".....rr..",
    ".....r...",
    ".........",
], {"r": (236, 84, 72, 255)})

HEART = [
    ".........",
    ".kk...kk.",
    "kppk.kppk",
    "kphpkpppk",
    "kpppppppk",
    ".kpppppk.",
    "..kpppk..",
    "...kpk...",
    "....k....",
]
HP = {"k": (120, 40, 70, 255), "p": (240, 112, 152, 255), "h": (255, 196, 214, 255)}
save("need_trust", HEART, HP)

# ---- traits (left <-> right) ----------------------------------------------------------
save("trait_shy", [
    "...g.....",
    "..gg..g..",
    "..g..gg..",
    "..gg.g...",
    "...g.gg..",
    "..gg..g..",
    "..g..gg..",
    "..g..g...",
    ".ggggggg.",
], {"g": (96, 180, 100, 255)})

save("trait_bold", [
    ".......s.",
    "......sss",
    "....fff s"[:0] + "....fff.s",
    "f..fffff.",
    "ffffffkf.",
    "f..fffff.",
    "....fff..",
    ".........",
    ".........",
], {"f": (255, 168, 72, 255), "k": K, "s": (255, 240, 150, 255)})

save("trait_solo", [
    ".........",
    ".........",
    ".........",
    ".b..bbb..",
    ".bbbbbkb.",
    ".b..bbb..",
    ".........",
    ".........",
    ".........",
], {"b": (126, 200, 242, 255), "k": K})

SOCIAL = [
    ".........",
    ".b.bbb...",
    ".bbbbbkb.",
    ".b.bbb...",
    ".........",
    "..c.ccc..",
    "..ccccckc",
    "..c.ccc..",
    ".........",
]
save("trait_social", SOCIAL, {"b": (126, 200, 242, 255), "c": (255, 168, 72, 255), "k": K})

save("trait_cautious", [
    ".........",
    ".........",
    "..lllll..",
    ".lllllll.",
    ".leekkel.",
    "..lllll..",
    ".........",
    ".........",
    ".........",
], {"l": (126, 200, 242, 255), "e": (214, 236, 248, 255), "k": K})

save("trait_curious", [
    ".......s.",
    "..lllll..",
    ".leeeeel.",
    "leeekkeel",
    "leeekkeel",
    ".leeeeel.",
    "..lllll..",
    ".........",
    ".........",
], {"l": (126, 200, 242, 255), "e": (214, 236, 248, 255), "k": K, "s": (255, 240, 150, 255)})

# ---- discoveries (roster) -------------------------------------------------------------
save("disc_fed", [
    ".........",
    "...kkk...",
    "..kohok..",
    ".kohhook.",
    ".koooook.",
    ".kooooxk.",
    "..kooxk..",
    "...kkk...",
    ".........",
], {"k": (92, 48, 24, 255), "o": (238, 150, 64, 255), "h": (255, 214, 140, 255), "x": (190, 100, 40, 255)})

save("disc_rest", [
    "...mmm.zz",
    "..mmm...z",
    ".mmm...z.",
    ".mmm...zz",
    ".mmm.....",
    ".mmmm....",
    "..mmmmm..",
    "...mmm...",
    ".........",
], {"m": (250, 228, 150, 255), "z": (126, 200, 242, 255)})

save("disc_startle", [
    "...yyy...",
    "...yyy...",
    "...yyy...",
    "...yyy...",
    "....y....",
    ".........",
    "...yyy...",
    "...yyy...",
    ".........",
], {"y": (255, 206, 72, 255)})

save("disc_social", SOCIAL, {"b": (126, 200, 242, 255), "c": (255, 168, 72, 255), "k": K})
save("disc_trust", HEART, HP)

save("disc_parent", [
    "...kkk...",
    "..keeek..",
    ".keehhek.",
    ".keehheek"[:9],
    ".keeeeek.",
    ".keeeeek.",
    ".keeeeek.",
    "..keeek..",
    "...kkk...",
], {"k": (120, 96, 60, 255), "e": (250, 236, 200, 255), "h": (255, 255, 240, 255)})

# ---- life stages (white silhouettes, tinted by the UI), 11x7 each ---------------------
save("stage_0", [
    "...........",
    "...........",
    "....w.ww...",
    "....wwwww..",
    "....w.ww...",
    "...........",
    "...........",
], {"w": W})
save("stage_1", [
    "...........",
    "...........",
    "...w..www..",
    "...wwwwwww.",
    "...w..www..",
    "...........",
    "...........",
], {"w": W})
save("stage_2", [
    "...........",
    "......www..",
    ".w...wwwww.",
    ".wwwwwwwwww",
    ".w...wwwww.",
    "......www..",
    "...........",
], {"w": W})
save("stage_3", [
    "......www..",
    ".w...wwwww.",
    ".ww.wwwwwww",
    ".wwwwwwwwww",
    ".ww.wwwwwww",
    ".w...wwwww.",
    "......www..",
], {"w": W})

# a small fish for the footer count
save("fish_small", [
    "...........",
    "......bbb..",
    ".b...bbbbb.",
    ".bbbbbbbkbb",
    ".b...bbbbb.",
    "......bbb..",
    "...........",
], {"b": (126, 200, 242, 255), "k": K})

# ---- currency ------------------------------------------------------------------------
# Currency masters are baked once to the exact legacy icon sizes.
from currency_art import write_ui
write_ui()

# ---- mini goldfish (15x9) for the card's trait sliders; recoloured per fish at runtime -----
_mini = [
    "......cc.....",
    "cc...ccl.....",
    ".cc.llllll...",
    "..cllllllwe..",
    "..cooooooool.",
    ".cc.ssoooo...",
    "cc....cc.....",
]
_mp = {"c": (242, 204, 146), "l": (236, 146, 67), "o": (232, 119, 55), "s": (203, 89, 41), "w": (255, 240, 210), "e": (22, 12, 10)}
_mi = Image.new("RGBA", (len(_mini[0]) + 2, len(_mini) + 2), (0, 0, 0, 0))
for _y, _r in enumerate(_mini):
    for _x, _ch in enumerate(_r):
        if _ch != ".":
            _mi.putpixel((_x + 1, _y + 1), _mp[_ch] + (255,))
_filled = {(x, y) for x in range(_mi.width) for y in range(_mi.height) if _mi.getpixel((x, y))[3] > 0}
for _x in range(_mi.width):                 # 1px 4-connected outline, same brown as the big fish
    for _y in range(_mi.height):
        if (_x, _y) not in _filled and any((_x + dx, _y + dy) in _filled for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
            _mi.putpixel((_x, _y), (78, 40, 27, 255))
_mi.save(OUT + "fish_mini.png")

print(sorted(f for f in os.listdir(OUT) if f.endswith(".png")))
