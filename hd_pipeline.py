"""FINPALS HD pipeline: bring every 32-PPU sprite up to 4x detail (128 PPU).

    python hd_pipeline.py            # process everything new or changed
    python hd_pipeline.py --force    # redo everything from the archived 1x originals
    python hd_pipeline.py PATH...    # just these files (e.g. after re-running one art script)

Then in Unity: FINPALS > HD > Apply HD Import Settings (PPU x4, borders/rects x4).

How it decides what to do with a PNG (Assets/Art + Assets/Resources, sprites at 32 PPU only):
  * in the manifest and its hash == the HD output we wrote  -> already HD, skipped
  * in the manifest but the file changed                     -> an art script wrote a fresh 1x
                                                                 version: archive it, upscale it
  * not in the manifest                                       -> new 1x art: archive, upscale
Originals live in ArtSource/px1x/<same path> so a better hd_kit can always be re-run on them.
Art with its own native 4x painter (NATIVE) and generated atlases (SKIP) are left alone.
For NEW art, the simplest path is: draw it at 32 PPU like before, then run this.
"""
import hashlib
import json
import os
import re
import shutil
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
ARCHIVE = os.path.join(ROOT, "ArtSource", "px1x")
MANIFEST = os.path.join(ROOT, "ArtSource", "hd_manifest.json")
SCAN = ["Assets/Art", "Assets/Resources"]
SKIP = [
    "Assets/Art/Fish/",               # native 4x (fish_kit DETAIL, goldfish/sunveil painters)
    "Assets/Art/Offspring12C/", "Assets/Art/Offspring12D/",   # generated gene atlases
    "Assets/Art/AppIcon/", "Assets/Resources/Fonts/", "Assets/Resources/GeneticsDebug/",
    "Assets/Resources/FinpalsNeural/",
    "Assets/Resources/Grass/", "Assets/Resources/AlgaeFX/",   # sampled by 32-PPU procedural FX (effects pass)
]
SKIP_RE = [re.compile(r"/Row(85|70)/"), re.compile(r"/Depth(85|70)/")]   # pre-drawn sizes: runtime scale now
NATIVE = []                            # folders painted natively at 4x (added as painters land)
SCALE = 4


def sha(path):
    with open(path, "rb") as f:
        return hashlib.sha1(f.read()).hexdigest()


def meta_info(png):
    """(is_sprite, ppu) from the .meta, or (False, None)."""
    m = png + ".meta"
    if not os.path.exists(m): return False, None
    t = open(m, encoding="utf-8", errors="ignore").read()
    sprite = re.search(r"^\s*textureType: 8\s*$", t, re.M) is not None
    p = re.search(r"spritePixelsToUnits: ([0-9.]+)", t)
    return sprite, float(p.group(1)) if p else None


def wanted(rel):
    r = rel.replace("\\", "/")
    if any(r.startswith(s) for s in SKIP + NATIVE): return False
    if any(x.search(r) for x in SKIP_RE): return False
    return True


def load_manifest():
    if os.path.exists(MANIFEST):
        with open(MANIFEST, encoding="utf-8") as f:
            return {it["path"]: it for it in json.load(f)["items"]}
    return {}


def save_manifest(man):
    os.makedirs(os.path.dirname(MANIFEST), exist_ok=True)
    with open(MANIFEST, "w", encoding="utf-8") as f:
        json.dump({"items": sorted(man.values(), key=lambda it: it["path"])}, f, indent=1)


def register_native(paths, ppu1x=32):
    """Art painted natively at 4x (fish_hd.py, ...): record it so the importer sets 128 PPU and
    the generic upscaler never touches it."""
    man = load_manifest()
    for rel in paths:
        rel = rel.replace("\\", "/")
        man[rel] = {"path": rel, "ppu1x": ppu1x, "scale": SCALE, "mode": "native", "out_hash": sha(os.path.join(ROOT, rel))}
    save_manifest(man)


def work(job):
    rel, src = job
    import hd_kit
    img = np.array(Image.open(src).convert("RGBA"))
    out = hd_kit.hd(img)
    dst = os.path.join(ROOT, rel)
    Image.fromarray(out).save(dst)
    return rel, img.shape[1], img.shape[0], sha(dst)


def main(argv):
    force = "--force" in argv
    only = [a.replace("\\", "/") for a in argv if not a.startswith("--")]
    man = load_manifest()
    jobs = []
    files = []
    if only:
        files = [os.path.relpath(os.path.join(ROOT, p), ROOT).replace("\\", "/") for p in only]
    else:
        for base in SCAN:
            for d, _, fs in os.walk(os.path.join(ROOT, base)):
                for fn in fs:
                    if fn.lower().endswith(".png"):
                        files.append(os.path.relpath(os.path.join(d, fn), ROOT).replace("\\", "/"))
    for rel in sorted(files):
        if not wanted(rel): continue
        absp = os.path.join(ROOT, rel)
        sprite, ppu = meta_info(absp)
        entry = man.get(rel)
        if entry is not None and entry.get("mode") == "native": continue     # painted at 4x by its own script
        if entry is None and (not sprite or ppu != 32): continue
        arch = os.path.join(ARCHIVE, rel)
        cur = sha(absp)
        if entry is not None and cur == entry.get("out_hash") and not force:
            continue                                    # already HD
        if entry is None or cur != entry.get("out_hash"):
            # never archive an HD image as a "1x original" (a run that died before saving the
            # manifest): if the file is exactly 4x the archived copy, it's our output
            is_ours = False
            if os.path.exists(arch):
                with Image.open(absp) as a, Image.open(arch) as b:
                    is_ours = a.size == (b.size[0] * SCALE, b.size[1] * SCALE)
            if is_ours and not force:
                man[rel] = {"path": rel, "ppu1x": 32, "scale": SCALE, "out_hash": cur}
                continue
            if not is_ours:
                os.makedirs(os.path.dirname(arch), exist_ok=True)
                shutil.copy2(absp, arch)                # fresh 1x source
        jobs.append((rel, arch))
        man[rel] = {"path": rel, "ppu1x": 32, "scale": SCALE, "out_hash": None}
    print(f"{len(jobs)} sprites to upscale")
    done = 0
    with ProcessPoolExecutor(max_workers=max(1, (os.cpu_count() or 4) - 1)) as ex:
        for rel, w, h, out_hash in ex.map(work, jobs, chunksize=4):
            man[rel].update(out_hash=out_hash, w1x=w, h1x=h)
            done += 1
            if done % 100 == 0:
                print(f"  {done}/{len(jobs)}"); save_manifest(man)
    save_manifest(man)
    print(f"done: {done} upscaled; manifest has {len(man)} entries")


if __name__ == "__main__":
    sys.path.insert(0, ROOT)
    main(sys.argv[1:])
