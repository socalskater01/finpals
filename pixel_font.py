"""
Generate a crisp pixel TrueType font ("PixelTank") from a hand-encoded 5x7 bitmap.
Each 'on' pixel becomes a filled square in the outline, so it stays perfectly
blocky at any integer size. Uppercase glyph shapes; lowercase is mapped to them
too, so any UI string renders in the retro all-caps pixel look.

Output: Assets/Resources/PixelTank.ttf  (so Resources.Load<Font>("PixelTank") works)

Requires: fonttools
"""

import os
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

PX = 100          # font units per pixel
GW, GH = 5, 7     # glyph pixel size
ADV = 6 * PX      # advance (5 + 1 spacing)
ASC = GH * PX     # 700
DESC = -PX        # -100

# 5x7 glyphs, row 0 = top. '#' = filled.
G = {
 "space": ["....."]*7,
 "A": [".###.","#...#","#...#","#####","#...#","#...#","#...#"],
 "B": ["####.","#...#","#...#","####.","#...#","#...#","####."],
 "C": [".####","#....","#....","#....","#....","#....",".####"],
 "D": ["###..","#..#.","#...#","#...#","#...#","#..#.","###.."],
 "E": ["#####","#....","#....","####.","#....","#....","#####"],
 "F": ["#####","#....","#....","####.","#....","#....","#...."],
 "G": [".####","#....","#....","#.###","#...#","#...#",".####"],
 "H": ["#...#","#...#","#...#","#####","#...#","#...#","#...#"],
 "I": ["#####","..#..","..#..","..#..","..#..","..#..","#####"],
 "J": ["..###","...#.","...#.","...#.","#..#.","#..#.",".##.."],
 "K": ["#...#","#..#.","#.#..","##...","#.#..","#..#.","#...#"],
 "L": ["#....","#....","#....","#....","#....","#....","#####"],
 "M": ["#...#","##.##","#.#.#","#.#.#","#...#","#...#","#...#"],
 "N": ["#...#","#...#","##..#","#.#.#","#..##","#...#","#...#"],
 "O": [".###.","#...#","#...#","#...#","#...#","#...#",".###."],
 "P": ["####.","#...#","#...#","####.","#....","#....","#...."],
 "Q": [".###.","#...#","#...#","#...#","#.#.#","#..#.",".##.#"],
 "R": ["####.","#...#","#...#","####.","#.#..","#..#.","#...#"],
 "S": [".####","#....","#....",".###.","....#","....#","####."],
 "T": ["#####","..#..","..#..","..#..","..#..","..#..","..#.."],
 "U": ["#...#","#...#","#...#","#...#","#...#","#...#",".###."],
 "V": ["#...#","#...#","#...#","#...#","#...#",".#.#.","..#.."],
 "W": ["#...#","#...#","#...#","#.#.#","#.#.#","##.##","#...#"],
 "X": ["#...#","#...#",".#.#.","..#..",".#.#.","#...#","#...#"],
 "Y": ["#...#","#...#",".#.#.","..#..","..#..","..#..","..#.."],
 "Z": ["#####","....#","...#.","..#..",".#...","#....","#####"],
 "d0": [".###.","#...#","#..##","#.#.#","##..#","#...#",".###."],
 "d1": ["..#..",".##..","..#..","..#..","..#..","..#..",".###."],
 "d2": [".###.","#...#","....#","...#.","..#..",".#...","#####"],
 "d3": ["#####","...#.","..#..","...#.","....#","#...#",".###."],
 "d4": ["...#.","..##.",".#.#.","#..#.","#####","...#.","...#."],
 "d5": ["#####","#....","####.","....#","....#","#...#",".###."],
 "d6": ["..##.",".#...","#....","####.","#...#","#...#",".###."],
 "d7": ["#####","....#","...#.","..#..",".#...",".#...",".#..."],
 "d8": [".###.","#...#","#...#",".###.","#...#","#...#",".###."],
 "d9": [".###.","#...#","#...#",".####","....#","...#.",".##.."],
 "colon":  [".....","..#..","..#..",".....","..#..","..#.."," ....."][:7],
 "percent":["#...#","#..#.","...#.","..#..",".#...","#..##","...##"],
 "hyphen": [".....",".....",".....",".###.",".....",".....","....."],
 "period": [".....",".....",".....",".....",".....",".##..",".##.."],
 "comma":  [".....",".....",".....",".....",".##..",".##..",".#..."],
 "question":[".###.","#...#","....#","...#.","..#..",".....","..#.."],
 "exclam": ["..#..","..#..","..#..","..#..","..#..",".....","..#.."],
 "slash":  ["....#","....#","...#.","..#..",".#...","#....","#...."],
 "parenleft": ["...#.","..#..",".#...",".#...",".#...","..#..","...#."],
 "parenright":[".#...","..#..","...#.","...#.","...#.","..#..",".#..."],
 "plus":      [".....","..#..","..#..","#####","..#..","..#..","....."],
 "quotesingle":["..#..","..#..",".#...",".....",".....",".....","....."],
}
# normalise any stray spacing
for k in G:
    G[k] = [row.replace(" ", ".")[:GW].ljust(GW, ".") for row in G[k]][:GH]

PUNCT = {"space":0x20,"colon":0x3A,"percent":0x25,"hyphen":0x2D,"period":0x2E,
         "comma":0x2C,"question":0x3F,"exclam":0x21,"slash":0x2F,
         "parenleft":0x28,"parenright":0x29,"plus":0x2B,"quotesingle":0x27}


def glyph_pen(rows):
    pen = TTGlyphPen(None)
    for r in range(GH):
        row = rows[r]
        c = 0
        while c < GW:
            if row[c] == '#':
                c0 = c
                while c < GW and row[c] == '#':
                    c += 1
                x0, x1 = c0 * PX, c * PX
                y1 = (GH - r) * PX
                y0 = y1 - PX
                pen.moveTo((x0, y0)); pen.lineTo((x0, y1)); pen.lineTo((x1, y1)); pen.lineTo((x1, y0)); pen.closePath()
            else:
                c += 1
    return pen.glyph()


def main():
    names = ["A","B","C","D","E","F","G","H","I","J","K","L","M","N","O","P","Q","R","S","T","U","V","W","X","Y","Z"]
    digits = ["d0","d1","d2","d3","d4","d5","d6","d7","d8","d9"]
    order = [".notdef", "space"] + names + digits + [k for k in PUNCT if k != "space"]

    fb = FontBuilder(GH * PX + 3 * PX, isTTF=True)   # unitsPerEm ~ 1000
    fb.setupGlyphOrder(order)

    cmap = {}
    for n in names: cmap[ord(n)] = n; cmap[ord(n.lower())] = n           # upper + lower -> same glyph
    for i, n in enumerate(digits): cmap[ord(str(i))] = n
    for n, cp in PUNCT.items(): cmap[cp] = n
    fb.setupCharacterMap(cmap)

    glyfs = {".notdef": TTGlyphPen(None).glyph()}
    for n in order:
        if n == ".notdef": continue
        glyfs[n] = glyph_pen(G[n])
    fb.setupGlyf(glyfs)

    fb.setupHorizontalMetrics({n: (ADV, 0) for n in order})
    fb.setupHorizontalHeader(ascent=ASC, descent=DESC)
    fb.setupNameTable({"familyName": "PixelTank", "styleName": "Regular",
                       "fullName": "PixelTank", "psName": "PixelTank-Regular"})
    fb.setupOS2(sTypoAscender=ASC, sTypoDescender=DESC, usWinAscent=ASC, usWinDescent=-DESC,
                sCapHeight=ASC, sxHeight=ASC)
    fb.setupPost()

    os.makedirs(os.path.join("Assets", "Resources"), exist_ok=True)
    out = os.path.join("Assets", "Resources", "PixelTank.ttf")
    fb.save(out)
    print("wrote", out, "glyphs:", len(order))


if __name__ == "__main__":
    main()
