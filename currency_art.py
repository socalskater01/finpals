"""Restore approved currency exports when rebuilding the original Pillow art sets.

The image-generation masters and native-size exports live in ArtSource/Currency.
Rebake from the masters through Unity: Tools/Tiny Tides/Rebuild Currency Art.
This copier does not redraw or rescale the approved pixels.
"""
from pathlib import Path
from shutil import copyfile

ROOT = Path(__file__).resolve().parent


def write_ui():
    _copy("UI", ("shell.png", "pearl.png"), "Assets/Resources/UI")


def write_gift():
    _copy("Gift", ("shell.png", "pearl.png", *(f"coin_{i}.png" for i in range(4))), "Assets/Art/Gift")


def _copy(group, names, destination):
    target = ROOT / destination
    target.mkdir(parents=True, exist_ok=True)
    for name in names:
        copyfile(ROOT / "ArtSource/Currency/Exports" / group / name, target / name)


if __name__ == "__main__":
    write_ui()
    write_gift()
