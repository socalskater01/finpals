"""Paint EVERY fish natively at 4x detail (128 PPU) and register the files with the HD pipeline.

    python fish_hd.py            then in Unity: FINPALS > HD > Rebuild HD Fish

Per species: swim_0..7 + turn_in/out (tilt and far-back sizes are done at runtime now), the
pufferfish Half/Puffed sets, the seahorse Hold sets, shop.png and the UI icons (fish_<id>,
_card, _mini). Old tilt_*/Depth* files are left for the Unity step, which unhooks them from the
prefabs first and then deletes them (deleting first would leave fish with missing sprites).
"""
import glob
import os

import fish_kit
import fish_turn_frames as turn
import hd_pipeline

fish_kit.DETAIL = 4


def turns(d, line):
    p = os.path.join(d, "swim_0.png")
    if os.path.exists(p):
        turn.clear_old(d)
        turn.make(p, d, line)


def main():
    written = []
    import fish_species_art as F
    F.main()
    for cls in F.SPECIES:
        d = f"Assets/Art/Fish/{cls.name.capitalize()}/Swim"
        turns(d, fish_kit.LINE_HD)
    import seahorse_art as SH
    for cls, folder in ((SH.RainbowSeahorse, "Seahorse"), (SH.PygmySeahorse, "Pygmy"), (SH.LeafySeadragon, "Seadragon")):
        SH.export(cls, folder)
        turns(f"Assets/Art/Fish/{folder}/Swim", fish_kit.LINE_HD)
    import goldfish_4x_art as G
    G.main()
    import sunveil_art as SV
    SV.main()
    # everything these scripts just wrote is native HD art
    for folder in glob.glob("Assets/Art/Fish/*/"):
        for p in glob.glob(folder + "**/*.png", recursive=True):
            r = p.replace("\\", "/")
            if "/Depth85/" in r or "/Depth70/" in r or "/tilt_" in r or os.path.basename(r).startswith("tilt_"):
                continue
            if os.path.getmtime(p) > START:
                written.append(r)
    for p in glob.glob("Assets/Resources/UI/fish_*.png"):
        if os.path.getmtime(p) > START:
            written.append(p.replace("\\", "/"))
    hd_pipeline.register_native(written)
    print(len(written), "native HD fish files registered")


if __name__ == "__main__":
    import time
    START = time.time() - 1
    main()
