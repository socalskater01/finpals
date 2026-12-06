"""FISH COSMETICS art + catalogue (trails, glows, sheens, buddies, toppers, mood bubbles) and the
tilted message-bottle frames.

  Assets/Resources/Cosmetics/p_<name>.png      trail particles (white/grey, tinted in game)
  Assets/Resources/Cosmetics/c_<name>.png      coloured sprites: buddies, toppers, mood bubbles
  Assets/Resources/UI/cos_<id>.png             26 x 18 shop icons
  Assets/Art/Cosmetics/<id>_art.png            64 x 40 unlock-window pictures
  Assets/Resources/Economy/bottle_t<i>_<g>.png the message bottle tilted -40..+40 deg (i = 0..8),
                                               g = 0 plain / 1 glint; drawn rotsprite-style
  cosmetics_catalog.tsv                        one line per cosmetic: the prefab builder reads it

Run from the project root:  python cosmetics_art.py
"""
import colorsys
import math
import os

import numpy as np
from PIL import Image

COS = "Assets/Resources/Cosmetics"
UI = "Assets/Resources/UI"
ART = "Assets/Art/Cosmetics"
ECO = "Assets/Resources/Economy"
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0


def from_rows(rows, pal):
    h, w = len(rows), len(rows[0])
    for r in rows:
        assert len(r) == w, ("ragged sprite", rows)
    im = np.zeros((h, w, 4), np.uint8)
    for y, r in enumerate(rows):
        for x, ch in enumerate(r):
            if ch in pal:
                im[y, x] = pal[ch]
    return im


# ------------------------------------------------------------------ trail particles (white, tinted)
W_, G_, D_ = (255, 255, 255, 255), (200, 200, 200, 255), (150, 150, 150, 200)
PARTICLES = {
    "spark_0": ["...", ".W.", "..."],
    "spark_1": [".....", "..W..", ".WWW.", "..W..", "....."],
    "spark_2": ["...g...", "...W...", "..gWg..", "gWWWWWg", "..gWg..", "...W...", "...g..."],
    "bubble": [".gWg.", "g...W", "W...g", "g...g", ".ggg."],
    "heart": [".WW.WW.", "WWWWWWW", "WWWWWWW", ".WWWWW.", "..WWW..", "...W..."],
    "dot": ["gWg", "WWW", "gWg"],
    "star": ["..W..", ".WWW.", "WWWWW", ".W.W.", "W...W"],
    "px": ["W"],
    "snow_0": ["..W..", "W.W.W", ".WWW.", "W.W.W", "..W.."],
    "snow_1": [".W.", "WgW", ".W."],
    "note_0": ["..WW.", "..W.W", "..W..", ".WW..", "WWW..", ".W..."],
    "note_1": [".WWWW", ".W..W", ".W..W", "WW.WW", "WW.WW"],
    "petal_0": [".WW.", "WWWg", ".gg."],
    "petal_1": [".W", "WW", "Wg", ".g"],
    "leaf_0": ["..gWW", ".WWWW", "WWWg.", "g...."],
    "leaf_1": ["g....", "WWWg.", ".WWWW", "..gWW"],
    "coin_0": [".ggg.", "gWWWg", "gWgWg", "gWWWg", ".ggg."],
    "coin_1": [".gg.", "gWWg", "gWgg", "gWWg", ".gg."],
    "coin_2": ["gW", "gW", "gW", "gW", "gW"],
    "ink_0": ["gWg", "WWW", "gWg"],
    "ink_1": [".ggg.", "gWWWg", "gWWWg", "gWWWg", ".ggg."],
    "ink_2": ["..g.g..", ".g.W.g.", "g.WWW.g", ".WW.WW.", "g.WWW.g", ".g.W.g.", "..g.g.."],
    "bolt_0": ["..WW.", "..W..", ".WW..", ".WWW.", "...W.", "..W..", ".W..."],
    "bolt_1": [".WW..", "..W..", "..WW.", ".WWW.", ".W...", "..W..", "...W."],
    "feather": ["....gWW", "..gWWW.", ".WWWg..", "Wg....."],
}

# ------------------------------------------------------------------ coloured sprites
def rgba(r, g, b, a=255):
    return (r, g, b, a)


C_SPRITES = {
    # BUDDIES (face right)
    "jelly_0": (["..pppp..", ".pPPPPp.", "pPPwPPPp", "pppppppp", ".t.t.t..", ".t..t.t.", "..t.t..."],
                {"p": rgba(255, 140, 200, 230), "P": rgba(255, 190, 228, 210), "w": rgba(255, 255, 255), "t": rgba(255, 170, 220, 170)}),
    "jelly_1": (["..pppp..", ".pPPPPp.", ".pPwPPp.", ".pppppp.", "..t.t.t.", ".t.t.t..", ".t..t..."],
                {"p": rgba(255, 140, 200, 230), "P": rgba(255, 190, 228, 210), "w": rgba(255, 255, 255), "t": rgba(255, 170, 220, 170)}),
    "bubble_0": (["..ccc..", ".cwiic.", "cieieic", "ciiiiic", "ciimiic", ".ciiic.", "..ccc.."],
                 {"c": rgba(170, 230, 255), "w": rgba(255, 255, 255), "e": rgba(40, 70, 110), "m": rgba(255, 130, 160), "i": rgba(170, 225, 255, 70)}),
    "bubble_1": (["........", "..cccc..", ".cwiiic.", "cieiieic", "ciiimiic", ".ciiiic.", "..cccc.."],
                 {"c": rgba(170, 230, 255), "w": rgba(255, 255, 255), "e": rgba(40, 70, 110), "m": rgba(255, 130, 160), "i": rgba(170, 225, 255, 70)}),
    "seahorse_0": (["..ooo..", ".oooeoo", ".ooo...", "..oo...", ".fooo..", "..ooo..", "...oo..", "..o.o..", "...o..."],
                   {"o": rgba(255, 196, 90), "f": rgba(255, 236, 160), "e": rgba(50, 30, 30)}),
    "seahorse_1": (["..ooo..", ".oooeoo", ".ooo...", "..oo...", "..ooo..", ".fooo..", "...oo..", "...o.o.", "..oo..."],
                   {"o": rgba(255, 196, 90), "f": rgba(255, 236, 160), "e": rgba(50, 30, 30)}),
    "wisp_0": (["....ccc..", "..cCCCCc.", "ccCCCeCCc", ".cCCCCCc.", "c.cCCCc..", "....c...."],
               {"c": rgba(150, 225, 255, 170), "C": rgba(225, 250, 255, 235), "e": rgba(60, 80, 150)}),
    "wisp_1": (["....ccc..", "c.cCCCCc.", ".cCCCeCCc", "ccCCCCCc.", "..cCCCc..", "...c....."],
               {"c": rgba(150, 225, 255, 170), "C": rgba(225, 250, 255, 235), "e": rgba(60, 80, 150)}),
    # TOPPERS
    "halo": ([".yyyyyyy.", "yW.....yy", ".yyyyyyy."], {"y": rgba(255, 236, 140), "W": rgba(255, 255, 230)}),
    "star": (["...Y...", "..YYY..", "YYYWYYY", ".YYYYY.", "..YYY..", ".YY.YY.", ".Y...Y."],
             {"Y": rgba(255, 220, 90), "W": rgba(255, 255, 220)}),
    "crown": (["y...y...y", "yy.yry.yy", "yyyyyyyyy", "yRyyByyRy", "ddddddddd"],
              {"y": rgba(255, 210, 80), "d": rgba(200, 140, 40), "r": rgba(255, 255, 220), "R": rgba(230, 60, 80), "B": rgba(80, 150, 255)}),
    "blossom": ([".p...w...p.", "pYp.wYw.pYp", ".p.g.w.g.p.", "ggggggggggg"],
                {"p": rgba(255, 160, 200), "w": rgba(255, 250, 250), "Y": rgba(255, 220, 90), "g": rgba(110, 200, 110)}),
    "moon": (["...MMM...", "..MM.....", ".MM....s.", ".MM...sSs", ".MM....s.", "..MM.....", "...MMM..."],
             {"M": rgba(225, 232, 255), "s": rgba(255, 236, 160), "S": rgba(255, 255, 255)}),
}

BUBBLE = [".ooooooooo.", "oWWWWWWWWWo", "oWWWWWWWWWo", "oWWWWWWWWWo", "oWWWWWWWWWo", "oWWWWWWWWWo",
          ".ooooooooo.", "...oWo.....", "...oo......"]
MOOD_ICONS = {
    "heart": ([".r.r.", "rrrrr", "rrrrr", ".rrr.", "..r.."], rgba(240, 70, 110)),
    "note": (["..kk.", "..k.k", "..k..", "kkk..", "kk..."], rgba(60, 90, 200)),
    "bang": (["..k..", "..k..", "..k..", ".....", "..k.."], rgba(240, 130, 40)),
    "q": ([".kkk.", "....k", "..kk.", ".....", "..k.."], rgba(130, 80, 200)),
    "star": (["..k..", ".kkk.", "kkkkk", ".k.k.", "k...k"], rgba(240, 180, 30)),
}


def colour_sprites():
    for name, (rows, pal) in C_SPRITES.items():
        Image.fromarray(from_rows(rows, pal)).save(os.path.join(COS, "c_" + name + ".png"))
    for name, (rows, col) in MOOD_ICONS.items():
        im = from_rows(BUBBLE, {"o": rgba(40, 60, 100), "W": rgba(255, 255, 255)})
        ic = from_rows(rows, {"r": col, "k": col})
        for y in range(5):
            for x in range(5):
                if ic[y, x, 3]:
                    im[1 + y, 3 + x] = ic[y, x]
        Image.fromarray(im).save(os.path.join(COS, "c_mood_" + name + ".png"))


def particles():
    os.makedirs(COS, exist_ok=True)
    for name, rows in PARTICLES.items():
        Image.fromarray(from_rows(rows, {"W": W_, "g": G_, "d": D_})).save(os.path.join(COS, "p_" + name + ".png"))


# ------------------------------------------------------------------ the catalogue
RARITY_PRICE = {"Normal": (250, 1), "Uncommon": (400, 2), "Rare": (600, 4), "UltraRare": (900, 6)}
MYTHIC_PRICE = (1500, 12)

# kind, name, rarity, source (Shop/Seasonal/Earned/Mythic), colours, extra fields
COSMETICS = {}


def add(cid, prefab, kind, name, rarity, desc, colors, source="Shop", **kw):
    COSMETICS[cid] = dict(prefab=prefab, kind=kind, name=name, rarity=rarity, desc=desc, colors=colors, source=source, **kw)


# ---- TRAILS
add("trail_stardust", "StardustTrail", "Trail", "Stardust Trail", "Normal", "", [(255, 244, 200), (255, 214, 120)], particle="spark_1", particle_big="spark_2", keep=True, edge=(255, 230, 160))
add("trail_bubbles", "BubbleTrail", "Trail", "Bubble Trail", "Normal", "", [(200, 240, 255), (150, 210, 255)], particle="dot", particle_big="bubble", keep=True, edge=(180, 230, 255))
add("trail_hearts", "HeartTrail", "Trail", "Heart Trail", "Uncommon", "", [(255, 150, 190), (255, 110, 160)], particle="dot", particle_big="heart", keep=True, edge=(255, 160, 200))
add("trail_rainbow", "RainbowTrail", "Trail", "Rainbow Trail", "Rare", "", [(255, 255, 255), (255, 255, 255)], particle="spark_1", particle_big="spark_2", rainbow=True, keep=True, edge=(220, 200, 255))
add("trail_comet", "CometTail", "Trail", "Comet Tail", "UltraRare", "", [(255, 230, 140), (255, 120, 200)], particle="spark_1", particle_big="star", comet=True, keep=True, edge=(255, 200, 120))
add("trail_ink", "InkTrail", "Trail", "Ink Puffs", "Normal", "Little clouds of squid ink puff up behind your fish.",
    [(60, 50, 110), (95, 60, 150)], particles="ink_0,ink_1,ink_2", perUnit=4, idleRate=0.5, lifetime=1.4, rise=0.02)
add("trail_notes", "MusicTrail", "Trail", "Music Notes", "Uncommon", "Your fish hums as it swims - little notes float up behind it.",
    [(170, 215, 255), (255, 200, 240)], particles="note_0,note_1", randomFrame=1, perUnit=2.5, idleRate=0.6, lifetime=1.6, rise=0.25)
add("trail_bolts", "BoltTrail", "Trail", "Spark Bolts", "Rare", "Crackling little lightning sparks flick off your fish.",
    [(170, 240, 255), (255, 255, 160)], particles="bolt_0,bolt_1", randomFrame=1, blink=1, perUnit=4, idleRate=1, lifetime=0.45, rise=0)
add("trail_coins", "CoinTrail", "Trail", "Gold Coins", "Rare", "Spinning gold coins sink behind your fish. Part of the ROYAL SET.",
    [(255, 215, 90), (255, 190, 60)], particles="coin_0,coin_1,coin_2,coin_1", cycles=3, perUnit=2.5, idleRate=0.4, lifetime=1.6, rise=-0.35, set="royal")
add("trail_ghost", "GhostWake", "Trail", "Ghost Wake", "UltraRare", "Faded copies of your fish trail behind it like a spooky echo.",
    [(170, 220, 255), (200, 170, 255)], ghost=1, particles="")
add("trail_constellation", "ConstellationTrail", "Trail", "Constellation", "UltraRare", "Stars drop behind your fish and join up into a constellation.",
    [(255, 250, 210), (170, 200, 255)], constellation=1, particles="")
add("trail_snow", "SnowTrail", "Trail", "Snowflakes", "Uncommon", "WINTER ONLY. Snowflakes drift down behind your fish.",
    [(235, 248, 255), (190, 220, 255)], source="Seasonal", season=0, particles="snow_0,snow_1", randomFrame=1, perUnit=3, idleRate=0.8, lifetime=2.2, rise=-0.18)
add("trail_petals", "PetalTrail", "Trail", "Cherry Petals", "Uncommon", "SPRING ONLY. Cherry blossom petals flutter behind your fish.",
    [(255, 195, 218), (255, 160, 200)], source="Seasonal", season=1, particles="petal_0,petal_1", cycles=3, perUnit=3, idleRate=0.6, lifetime=2.0, rise=-0.12)
add("trail_fireflies", "FireflyTrail", "Trail", "Fireflies", "Uncommon", "SUMMER ONLY. Fireflies blink and drift around your fish.",
    [(220, 255, 120), (255, 240, 120)], source="Seasonal", season=2, particles="dot", blink=1, perUnit=2, idleRate=1.5, lifetime=2.4, rise=0.1)
add("trail_leaves", "LeafTrail", "Trail", "Autumn Leaves", "Uncommon", "AUTUMN ONLY. Red and orange leaves tumble behind your fish.",
    [(240, 150, 60), (220, 90, 50)], source="Seasonal", season=3, particles="leaf_0,leaf_1", cycles=2, perUnit=2.5, idleRate=0.5, lifetime=2.0, rise=-0.15)
add("trail_lovestruck", "LovestruckTrail", "Trail", "Lovestruck", "Rare", "EARNED: pet your fish 100 times. Hearts and sparkles everywhere!",
    [(255, 120, 170), (255, 180, 210)], source="Earned", earn="pets", earnGoal=100, particles="heart", perUnit=3, idleRate=0.8, lifetime=1.6, rise=0.25,
    extra="spark_2,spark_1,spark_0", extraPerUnit=3, extraLife=0.8)
add("trail_phoenix", "PhoenixPlume", "Trail", "Phoenix Plume", "Mythic", "MYTHIC. Blazing feathers and embers rise behind your fish.",
    [(255, 210, 90), (255, 90, 50)], source="Mythic", particles="feather", perUnit=3, idleRate=1, lifetime=1.6, rise=0.3,
    extra="dot,spark_0", extraPerUnit=10, extraLife=0.9, extraRise=0.5)
# ---- GLOWS
add("glow_soft", "SoftGlow", "Glow", "Soft Glow", "Normal", "", [(110, 240, 230), (60, 170, 180)], width=1, keep=True, edge=(120, 240, 230))
add("glow_sunfire", "SunfireGlow", "Glow", "Sunfire Glow", "Uncommon", "", [(255, 220, 110), (230, 150, 60)], width=2, keep=True, edge=(255, 214, 120))
add("glow_moonbeam", "MoonbeamGlow", "Glow", "Moonbeam Glow", "Rare", "", [(220, 235, 255), (130, 160, 230)], width=2, keep=True, edge=(210, 225, 255))
add("glow_ember", "EmberGlow", "Glow", "Ember Glow", "Rare", "", [(255, 140, 60), (200, 50, 40)], width=2, keep=True, edge=(255, 140, 80))
add("glow_prismatic", "PrismaticAura", "Glow", "Prismatic Aura", "UltraRare", "", [(255, 255, 255), (255, 255, 255)], width=2, rainbow=True, keep=True, edge=(255, 210, 255))
add("glow_shadow", "ShadowGlow", "Glow", "Shadow Outline", "Normal", "A dark outline - makes pale fish stand out against the water.",
    [(18, 16, 40), (40, 30, 70)], width=2, pulse=0.1, alphaA=0.9, alphaB=0.55)
add("glow_toxic", "ToxicGlow", "Glow", "Toxic Glow", "Uncommon", "A bubbling radioactive green glow that pulses fast.",
    [(150, 255, 90), (60, 200, 60)], width=2, pulse=0.5, pulseSeconds=1.2)
add("glow_heartbeat", "HeartbeatGlow", "Glow", "Heartbeat", "Uncommon", "A rosy glow that pulses ba-dum, ba-dum like a heartbeat.",
    [(255, 90, 130), (210, 50, 90)], width=2, heartbeat=1, pulse=0.75, pulseSeconds=1.1)
add("glow_royal", "RoyalGlow", "Glow", "Royal Gilt", "Rare", "A rich gold outline fit for royalty. Part of the ROYAL SET.",
    [(255, 225, 120), (220, 160, 50)], width=2, pulse=0.2, set="royal")
add("glow_starlight", "StarlightGlow", "Glow", "Starlight", "UltraRare", "A silvery outline with tiny stars twinkling all around it.",
    [(205, 218, 255), (110, 130, 220)], width=2, twinkle=0.14, pulse=0.15)
add("glow_aurora", "AuroraFins", "Glow", "Aurora Fins", "UltraRare", "Northern-lights colours flow around your fish from nose to tail.",
    [(90, 255, 180), (150, 110, 255)], width=2, flow=1, pulse=0.1)
add("glow_champion", "ChampionGlow", "Glow", "Champion", "Rare", "EARNED: raise a fish to care level 10. A gleaming gold champion's glow.",
    [(255, 242, 170), (255, 185, 70)], width=2, twinkle=0.07, pulse=0.25, source="Earned", earn="level", earnGoal=10)
add("glow_nebula", "NebulaGlow", "Glow", "Nebula", "Mythic", "MYTHIC. Swirling galaxy colours with stars twinkling in them.",
    [(210, 120, 255), (80, 150, 255)], width=2, flow=1, twinkle=0.12, pulse=0.15, source="Mythic")
# ---- SHEENS
add("sheen_pearl", "PearlSheen", "Sheen", "Pearl Sheen", "Uncommon", "A soft pearly shine sweeps across your fish now and then.",
    [(255, 245, 252), (200, 230, 255)], sheenSeconds=3.5)
add("sheen_gold", "GoldLeafSheen", "Sheen", "Gold Leaf", "Rare", "A flash of gold sweeps across your fish like polished gold leaf.",
    [(255, 250, 210), (255, 226, 130)], sheenSeconds=3.0)
add("sheen_opal", "OpalSheen", "Sheen", "Opal", "UltraRare", "A rainbow opal shimmer rolls across your fish.",
    [(255, 255, 255), (255, 255, 255)], rainbow=True, sheenSeconds=2.6)
# ---- BUDDIES
add("buddy_jelly", "BabyJelly", "Buddy", "Baby Jelly", "Uncommon", "A tiny pink jellyfish that bobs along after your fish.",
    [(255, 160, 210), (255, 160, 210)], frames="jelly_0,jelly_1", fps=2.5)
add("buddy_bubble", "BubbleSprite", "Buddy", "Bubble Sprite", "Rare", "A cheeky little bubble friend that follows your fish everywhere.",
    [(170, 230, 255), (170, 230, 255)], frames="bubble_0,bubble_1", fps=3)
add("buddy_seahorse", "MiniSeahorse", "Buddy", "Mini Seahorse", "Rare", "A teeny seahorse that tags along beside your fish.",
    [(255, 196, 90), (255, 196, 90)], frames="seahorse_0,seahorse_1", fps=3)
add("buddy_wisp", "SpiritWisp", "Buddy", "Spirit Wisp", "Mythic", "MYTHIC. A glowing spirit fish that follows yours, leaving stardust.",
    [(200, 245, 255), (150, 225, 255)], frames="wisp_0,wisp_1", fps=5, source="Mythic", extra="spark_1,spark_0", extraPerUnit=6, extraLife=0.7)
# ---- TOPPERS
add("top_halo", "HaloTopper", "Topper", "Halo", "Uncommon", "A little golden halo floats above your fish. Such an angel.",
    [(255, 236, 140), (255, 236, 140)], frames="halo")
add("top_star", "StarTopper", "Topper", "Twinkle Star", "Rare", "A twinkling star bobs above your fish's head.",
    [(255, 220, 90), (255, 220, 90)], frames="star", twinkle=1)
add("top_crown", "RoyalCrown", "Topper", "Royal Crown", "UltraRare", "A jewelled crown. Wear it with Royal Gilt and Gold Coins for the ROYAL SET.",
    [(255, 210, 80), (255, 210, 80)], frames="crown", twinkle=1, set="royal")
add("top_blossom", "BlossomCrown", "Topper", "Blossom Crown", "Rare", "EARNED: hatch 10 baby fish. A crown of flowers for a proud parent.",
    [(255, 160, 200), (255, 160, 200)], frames="blossom", source="Earned", earn="fry", earnGoal=10)
add("top_moon", "MoonCrown", "Topper", "Moon Crown", "Mythic", "MYTHIC. A glowing crescent moon and star float above your fish.",
    [(225, 232, 255), (255, 236, 160)], frames="moon", twinkle=1, source="Mythic")
# ---- MOOD BUBBLES
add("mood_love", "LoveBubbles", "Mood", "Love Bubbles", "Normal", "Your fish pops a heart when you feed it, pet it, or it comes to say hi.",
    [(240, 70, 110), (240, 70, 110)], frames="mood_heart")
add("mood_song", "SingSong", "Mood", "Sing-Song", "Uncommon", "Your fish sings a little note when you feed it, pet it, or it comes to say hi.",
    [(60, 90, 200), (60, 90, 200)], frames="mood_note")
add("mood_chatter", "Chatterbox", "Mood", "Chatterbox", "Rare", "Your fish has LOTS to say: hearts, notes, stars, ! and ?",
    [(240, 130, 40), (240, 130, 40)], frames="mood_heart,mood_note,mood_star,mood_bang,mood_q")


# ------------------------------------------------------------------ shop pictures
FISH = [  # a little round fish facing right (o = body, f = fin, e = eye, l = light belly)
    "....ff......",
    "f..ooooo....",
    "ff.oooooo...",
    "fffoooooeoo.",
    "ff.ollllooo.",
    "f..ooooo....",
    "....ff......",
]
BIG_FISH = [
    ".......fff..........",
    "......ffff..........",
    "f...oooooooo........",
    "ff.oooooooooo.......",
    "fffooooooooooo......",
    "ffffoooooooooeooo...",
    "ffffoooollllloooo...",
    "fffoolllllllloo.....",
    "ff..oooooooooo......",
    "f.....ffff..........",
    "......fff...........",
]


def _water(w, h):
    im = np.zeros((h, w, 4), np.uint8)
    top, deep = (40, 100, 120), (10, 30, 52)
    for y in range(h):
        for x in range(w):
            v = y / (h - 1)
            q = min(3, max(0, int(v * 4 + (BAYER[y % 4][x % 4] - 0.5) * 0.9)))
            t = q / 3
            im[y, x] = tuple(int(top[i] + (deep[i] - top[i]) * t) for i in range(3)) + (255,)
    return im


def _frame(im, edge, glow):
    h, w = im.shape[:2]
    for x in range(w):
        for y in range(h):
            if min(x, y, w - 1 - x, h - 1 - y) == 0:
                im[y, x] = edge
    out = np.zeros((h + 2, w + 2, 4), np.uint8)
    for x in range(w + 2):
        for y in range(h + 2):
            if (x in (0, w + 1)) != (y in (0, h + 1)):
                out[y, x] = glow
    out[1:h + 1, 1:w + 1] = im
    return out


def _stamp(im, rows, ox, oy, pal):
    for y, r in enumerate(rows):
        for x, ch in enumerate(r):
            if ch in pal and 0 <= oy + y < im.shape[0] and 0 <= ox + x < im.shape[1]:
                im[oy + y, ox + x] = pal[ch]


def _paste(im, spr, ox, oy, alpha=1.0):
    for y in range(spr.shape[0]):
        for x in range(spr.shape[1]):
            a = spr[y, x, 3] / 255.0 * alpha
            if a > 0 and 0 <= oy + y < im.shape[0] and 0 <= ox + x < im.shape[1]:
                im[oy + y, ox + x, :3] = (im[oy + y, ox + x, :3] * (1 - a) + spr[y, x, :3] * a).astype(np.uint8)


def _mask(rows):
    return [[ch != "." for ch in r] for r in rows]


def _rainbow(t, s=0.55):
    r, g, b = colorsys.hsv_to_rgb(t % 1.0, s, 1.0)
    return (int(r * 255), int(g * 255), int(b * 255))


def _lerp(a, b, t):
    return tuple(int(a[k] + (b[k] - a[k]) * t) for k in range(3))


FISH_PAL = {"o": (250, 150, 60, 255), "f": (255, 196, 110, 255), "e": (30, 20, 30, 255), "l": (255, 214, 160, 255)}


def _csprite(name):
    if name.startswith("mood_"):
        return np.array(Image.open(os.path.join(COS, "c_" + name + ".png")).convert("RGBA"))
    rows, pal = C_SPRITES[name]
    return from_rows(rows, pal)


def _outline(im, rows, ox, oy, cos, big):
    m = _mask(rows)
    fh, fw = len(rows), len(rows[0])
    h, w = im.shape[:2]
    cols = cos["colors"]
    width = cos.get("width", 1) if big else 1
    for y in range(-width, fh + width):
        for x in range(-width, fw + width):
            if 0 <= y < fh and 0 <= x < fw and m[y][x]:
                continue
            d = 99
            for dy in range(-width, width + 1):
                for dx in range(-width, width + 1):
                    yy, xx = y + dy, x + dx
                    if 0 <= yy < fh and 0 <= xx < fw and m[yy][xx] and abs(dx) + abs(dy) <= width:
                        d = min(d, abs(dx) + abs(dy))
            if d > width:
                continue
            if cos.get("rainbow"):
                c = _rainbow((x + y) / 18.0)
            elif cos.get("flow"):
                c = _lerp(cols[0], cols[1], 0.5 + 0.5 * math.sin(x / 3.0))
            else:
                c = cols[0] if d == 1 else cols[1]
            if cos.get("twinkle") and d == 1 and BAYER[(y + 2) % 4][(x * 3) % 4] > 0.86:
                c = (255, 255, 255)
            if d == 1 or BAYER[(oy + y) % 4][(ox + x) % 4] < 0.6:
                if 0 <= oy + y < h and 0 <= ox + x < w:
                    im[oy + y, ox + x] = c + (255,)


def picture(w, h, cid, cos):
    """A little fish showing off the cosmetic."""
    big = w > 40
    rows = BIG_FISH if big else FISH
    im = _water(w, h)
    fw, fh = len(rows[0]), len(rows)
    kind, cols = cos["kind"], cos["colors"]
    ox, oy = (w - fw) // 2 + (6 if big else 3), (h - fh) // 2
    if kind in ("Topper", "Mood"):
        oy += 3 if big else 2
    if kind == "Buddy":
        ox += 4 if big else 2
    after = []
    if kind == "Trail":
        if cos.get("ghost"):
            for i, a in enumerate((0.45, 0.28, 0.14)):
                g = np.zeros((fh, fw, 4), np.uint8)
                m = _mask(rows)
                for y in range(fh):
                    for x in range(fw):
                        if m[y][x]:
                            g[y, x] = _lerp(cols[0], cols[1], i / 2) + (255,)
                _paste(im, g, ox - (i + 1) * (7 if big else 4), oy + (1 if i % 2 else 0), a)
        elif cos.get("constellation"):
            pts = []
            n = 5 if big else 3
            for i in range(n):
                t = i / max(1, n - 1)
                pts.append((ox - 3 - int(t * (ox - 3)), oy + fh // 2 + int(math.sin(t * 7 + 1) * (6 if big else 3))))
            for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
                steps = max(abs(x1 - x0), abs(y1 - y0))
                for s in range(0, steps + 1, 2):
                    x, y = x0 + (x1 - x0) * s // max(1, steps), y0 + (y1 - y0) * s // max(1, steps)
                    if 0 <= y < h and 0 <= x < w:
                        im[y, x] = cols[1] + (255,)
            for x, y in pts:
                _stamp(im, PARTICLES["spark_1"], x - 2, y - 2, {"W": cols[0] + (255,)})
        else:
            names = (cos.get("particles") or cos.get("particle_big" if big else "particle")).split(",")
            if not big and "particle" in cos:
                names = [cos["particle"]]
            elif big and "particle_big" in cos:
                names = [cos["particle_big"]]
            n = 7 if big else 4
            for i in range(n):
                t = i / max(1, n - 1)
                sprite = PARTICLES[names[i % len(names)]]
                if not big and len(sprite) > 5:
                    sprite = PARTICLES[names[-1]] if len(PARTICLES[names[-1]]) <= 5 else PARTICLES["spark_1"]
                px = ox - 3 - int(t * (ox - 2))
                py = oy + fh // 2 - len(sprite) // 2 + int(math.sin(t * 5 + 1) * (4 if big else 2))
                py += int(t * (4 if big else 2)) if cos.get("rise", 0) < 0 else -int(t * (3 if big else 1)) if cos.get("rise", 0) > 0.2 else 0
                col = _rainbow(t) if cos.get("rainbow") else _lerp(cols[0], cols[1], t)
                if cos.get("comet"):
                    for k in range(int(ox - px)):
                        if BAYER[(py + 1) % 4][(px + k) % 4] < 0.85 - t * 0.5:
                            im[min(h - 1, oy + fh // 2), px + k] = col + (255,)
                _stamp(im, sprite, px, py, {"W": col + (255,), "g": tuple(int(c * 0.75) for c in col) + (255,)})
                if cos.get("extra") and big:
                    ex = PARTICLES[cos["extra"].split(",")[0]]
                    _stamp(im, ex, px + 3, py - 4 + (i % 2) * 8, {"W": (255, 255, 230, 255), "g": col + (255,)})
    elif kind == "Glow":
        _outline(im, rows, ox, oy, cos, big)
    elif kind == "Buddy":
        spr = _csprite(cos["frames"].split(",")[0])
        bx, by = ox - spr.shape[1] - (3 if big else 1), oy - (2 if big else 1)
        if not big:  # tiny icon: shrink by dropping every other row/col
            spr = spr[::2, ::2] if spr.shape[0] > 6 else spr
            by = oy - 1
        _paste(im, spr, bx, by)
        if cos.get("extra") and big:
            for i in range(3):
                _stamp(im, PARTICLES["spark_1"], bx - 5 - i * 5, by + 2 + (i % 2) * 4, {"W": cols[0] + (255,)})
    _stamp(im, rows, ox, oy, FISH_PAL)
    if kind == "Sheen":
        m = _mask(rows)
        for y in range(fh):
            for x in range(fw):
                if not m[y][x] or rows[y][x] == "e":
                    continue
                d = x - fw * 0.42 + (y - fh * 0.5) * 0.9
                if -1.6 < d < 1.6 or (big and 3.0 < d < 4.2):
                    t = (x + y) / (fw + fh)
                    c = _rainbow(t, 0.4) if cos.get("rainbow") else _lerp(cols[0], cols[1], t)
                    base = im[oy + y, ox + x, :3]
                    im[oy + y, ox + x, :3] = (base * 0.25 + np.array(c) * 0.75).astype(np.uint8)
    if kind == "Topper":
        spr = _csprite(cos["frames"])
        if not big and spr.shape[1] > 9:
            spr = spr[:, ::2] if spr.shape[1] > 9 else spr
        tx = ox + fw // 2 - spr.shape[1] // 2 + (2 if big else 1)
        _paste(im, spr, tx, oy - spr.shape[0] - (1 if big else 0) + (2 if big else 1))
        if cos.get("twinkle") and big:
            _stamp(im, PARTICLES["spark_1"], tx + spr.shape[1] - 1, oy - spr.shape[0] - 3, {"W": (255, 255, 230, 255)})
    if kind == "Mood":
        spr = _csprite(cos["frames"].split(",")[min(3, len(cos["frames"].split(",")) - 1)])
        if not big:
            spr = spr[::2, ::2]
        _paste(im, spr, ox + fw - (6 if big else 3), oy - spr.shape[0] + (3 if big else 2))
    edge = (tuple(cols[0]) + (255,)) if cos["source"] != "Mythic" else (255, 120, 220, 255)
    if cos.get("rainbow") or cos["kind"] == "Mood" or max(cols[0]) < 90:
        edge = {"Mood": (255, 240, 200, 255)}.get(cos["kind"], (220, 200, 255, 255)) if cos["source"] != "Mythic" else edge
    if max(cols[0]) < 90:
        edge = (150, 140, 200, 255)
    if "edge" in cos:
        edge = tuple(cos["edge"]) + (255,)
    return _frame(im, edge, edge[:3] + (130,))


def shop_pictures():
    os.makedirs(ART, exist_ok=True)
    for cid, cos in COSMETICS.items():
        Image.fromarray(picture(24, 16, cid, cos)).save(os.path.join(UI, "cos_" + cid + ".png"))
        Image.fromarray(picture(62, 38, cid, cos)).save(os.path.join(ART, cid + "_art.png"))


# ------------------------------------------------------------------ catalogue file for the prefab builder
FIELDS = ["particles", "randomFrame", "cycles", "perUnit", "idleRate", "lifetime", "rise", "blink", "ghost", "constellation",
          "extra", "extraPerUnit", "extraLife", "extraRise", "width", "pulse", "pulseSeconds", "heartbeat", "twinkle", "flow",
          "alphaA", "alphaB", "sheenSeconds", "frames", "fps", "season", "earn", "earnGoal", "set"]


def catalog():
    lines = []
    for cid, c in COSMETICS.items():
        if c.get("keep"):
            continue
        rar = c["rarity"]
        sh, pe = (0, 0) if c["source"] == "Earned" else MYTHIC_PRICE if rar == "Mythic" else RARITY_PRICE[rar]
        kv = dict(id=cid, prefab=c["prefab"], kind=c["kind"], name=c["name"], rarity="UltraRare" if rar == "Mythic" else rar,
                  source=c["source"], shells=sh, pearls=pe, desc=c["desc"], rainbow=1 if c.get("rainbow") else 0,
                  colorA="%d,%d,%d" % c["colors"][0], colorB="%d,%d,%d" % c["colors"][1])
        for f in FIELDS:
            if f in c:
                kv[f] = c[f]
        lines.append("\t".join("%s=%s" % (k, v) for k, v in kv.items()))
    with open("cosmetics_catalog.tsv", "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines) + "\n")
    return len(lines)


# ------------------------------------------------------------------ the tilted bottle
def rotsprite(img, deg):
    """Rotate pixel art without mush: scale up 8x, rotate (nearest), sample back down."""
    k = 8
    big = img.resize((img.width * k, img.height * k), Image.NEAREST)
    rot = big.rotate(deg, resample=Image.NEAREST, expand=True)
    w, h = rot.width // k, rot.height // k
    a = np.array(rot)
    out = np.zeros((h, w, 4), np.uint8)
    for y in range(h):
        for x in range(w):
            out[y, x] = a[y * k + k // 2, x * k + k // 2]
    return Image.fromarray(out)


def bottle_frames():
    for g in (0, 1):
        src = Image.open(os.path.join(ECO, "bottle_%d.png" % g)).convert("RGBA")
        for i, deg in enumerate(range(-40, 41, 10)):
            rotsprite(src, deg).save(os.path.join(ECO, "bottle_t%d_%d.png" % (i, g)))


if __name__ == "__main__":
    particles()
    colour_sprites()
    shop_pictures()
    n = catalog()
    bottle_frames()
    print("cosmetics art written;", len(COSMETICS), "cosmetics,", n, "new in catalogue")
