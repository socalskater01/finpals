"""Generate "PixelTiny": a crisp 3x5 pixel TrueType font for small text (title-screen tips...).

    python tiny_font.py      ->  Assets/Resources/PixelTiny.ttf

Same scale convention as PixelTank: at font size 10, one font pixel = one game pixel, so it
sits on the pixel grid next to the 5x7 font. Uppercase only (lowercase maps to it).
Requires: fonttools
"""
import os

from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

PX = 100
GW, GH = 3, 5
ADV = 4 * PX           # 3 + 1 spacing
ASC, DESC = GH * PX, -PX

G = {
    "A": [".#.", "#.#", "###", "#.#", "#.#"], "B": ["##.", "#.#", "##.", "#.#", "##."],
    "C": [".##", "#..", "#..", "#..", ".##"], "D": ["##.", "#.#", "#.#", "#.#", "##."],
    "E": ["###", "#..", "##.", "#..", "###"], "F": ["###", "#..", "##.", "#..", "#.."],
    "G": [".##", "#..", "#.#", "#.#", ".##"], "H": ["#.#", "#.#", "###", "#.#", "#.#"],
    "I": ["###", ".#.", ".#.", ".#.", "###"], "J": ["..#", "..#", "..#", "#.#", ".#."],
    "K": ["#.#", "#.#", "##.", "#.#", "#.#"], "L": ["#..", "#..", "#..", "#..", "###"],
    "M": ["#.#", "###", "###", "#.#", "#.#"], "N": ["###", "#.#", "#.#", "#.#", "#.#"],
    "O": [".#.", "#.#", "#.#", "#.#", ".#."], "P": ["##.", "#.#", "##.", "#..", "#.."],
    "Q": [".#.", "#.#", "#.#", "##.", ".##"], "R": ["##.", "#.#", "##.", "#.#", "#.#"],
    "S": [".##", "#..", ".#.", "..#", "##."], "T": ["###", ".#.", ".#.", ".#.", ".#."],
    "U": ["#.#", "#.#", "#.#", "#.#", "###"], "V": ["#.#", "#.#", "#.#", "#.#", ".#."],
    "W": ["#.#", "#.#", "###", "###", "#.#"], "X": ["#.#", "#.#", ".#.", "#.#", "#.#"],
    "Y": ["#.#", "#.#", ".#.", ".#.", ".#."], "Z": ["###", "..#", ".#.", "#..", "###"],
    "d0": ["###", "#.#", "#.#", "#.#", "###"], "d1": [".#.", "##.", ".#.", ".#.", "###"],
    "d2": ["##.", "..#", ".#.", "#..", "###"], "d3": ["##.", "..#", ".#.", "..#", "##."],
    "d4": ["#.#", "#.#", "###", "..#", "..#"], "d5": ["###", "#..", "##.", "..#", "##."],
    "d6": [".##", "#..", "###", "#.#", "###"], "d7": ["###", "..#", ".#.", ".#.", ".#."],
    "d8": ["###", "#.#", "###", "#.#", "###"], "d9": ["###", "#.#", "###", "..#", "##."],
    "space": ["...", "...", "...", "...", "..."], "colon": ["...", ".#.", "...", ".#.", "..."],
    "hyphen": ["...", "...", "###", "...", "..."], "period": ["...", "...", "...", "...", ".#."],
    "comma": ["...", "...", "...", ".#.", "#.."], "question": ["##.", "..#", ".#.", "...", ".#."],
    "exclam": [".#.", ".#.", ".#.", "...", ".#."], "quotesingle": [".#.", ".#.", "...", "...", "..."],
    "slash": ["..#", "..#", ".#.", "#..", "#.."], "plus": ["...", ".#.", "###", ".#.", "..."],
    "percent": ["#.#", "..#", ".#.", "#..", "#.#"], "parenleft": [".#.", "#..", "#..", "#..", ".#."],
    "parenright": [".#.", "..#", "..#", "..#", ".#."],
}
PUNCT = {"space": 0x20, "colon": 0x3A, "percent": 0x25, "hyphen": 0x2D, "period": 0x2E, "comma": 0x2C,
         "question": 0x3F, "exclam": 0x21, "slash": 0x2F, "parenleft": 0x28, "parenright": 0x29,
         "plus": 0x2B, "quotesingle": 0x27}


def glyph(rows):
    pen = TTGlyphPen(None)
    for r in range(GH):
        c = 0
        while c < GW:
            if rows[r][c] == "#":
                c0 = c
                while c < GW and rows[r][c] == "#":
                    c += 1
                y1 = (GH - r) * PX
                pen.moveTo((c0 * PX, y1 - PX)); pen.lineTo((c0 * PX, y1)); pen.lineTo((c * PX, y1)); pen.lineTo((c * PX, y1 - PX)); pen.closePath()
            else:
                c += 1
    return pen.glyph()


def main():
    letters = [chr(c) for c in range(ord("A"), ord("Z") + 1)]
    digits = [f"d{i}" for i in range(10)]
    order = [".notdef", "space"] + letters + digits + [k for k in PUNCT if k != "space"]
    fb = FontBuilder(1000, isTTF=True)                  # 100 units a pixel -> size 10 = 1 px per pixel
    fb.setupGlyphOrder(order)
    cmap = {}
    for n in letters: cmap[ord(n)] = n; cmap[ord(n.lower())] = n
    for i, n in enumerate(digits): cmap[ord(str(i))] = n
    for n, cp in PUNCT.items(): cmap[cp] = n
    fb.setupCharacterMap(cmap)
    glyfs = {".notdef": TTGlyphPen(None).glyph()}
    for n in order[1:]:
        glyfs[n] = glyph(G[n])
    fb.setupGlyf(glyfs)
    fb.setupHorizontalMetrics({n: (ADV, 0) for n in order})
    fb.setupHorizontalHeader(ascent=ASC, descent=DESC)
    fb.setupNameTable({"familyName": "PixelTiny", "styleName": "Regular", "fullName": "PixelTiny", "psName": "PixelTiny-Regular"})
    fb.setupOS2(sTypoAscender=ASC, sTypoDescender=DESC, usWinAscent=ASC, usWinDescent=-DESC, sCapHeight=ASC, sxHeight=ASC)
    fb.setupPost()
    out = os.path.join("Assets", "Resources", "PixelTiny.ttf")
    fb.save(out)
    print("wrote", out, len(order), "glyphs")


if __name__ == "__main__":
    main()
