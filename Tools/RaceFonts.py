"""Rebuild the two static UI fonts with Python 3 and fonttools==4.60.1.

Run from the repository root. Only regeneration needs the upstream fonts.
Use --check for an offline coverage and license check on the committed assets.
"""
import argparse
import hashlib
from pathlib import Path
import re
from urllib.request import urlopen

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

BASE = "https://raw.githubusercontent.com/google/fonts/99c71a05dd6b9e1224bd42d3ecef52ad91f72f65/ofl"
FONTS = Path("Assets/Resources/Fonts")
NOTICES = Path("Assets/StreamingAssets/FontLicenses")
CACHE = Path("Library/RaceFonts")
# Original family, weight, font hash, OFL.txt hash
SOURCES = [
    ("NotoSansJP", 640, "c2f3b4d463500a2ddcd3849cded1fceeb9fd6d1c32e6cbecd568453ba50fc68f",
     "1c05c68c34f9708415aada51f17e1b0092d2cea709bf4a94cd38114f9e73d7d9"),
    ("Oxanium", 720, "2ce01d946e1e1ffc8d7eecfffbda8623bedd63eaf811a20488c4b69af45babb0",
     "fe17c0f2581d71b4e1ea7e636e7f4877c29223e11bb1dd1a871e8c3f2a86336b"),
]


def source(family, file, name, digest):
    path = CACHE / name
    if not path.is_file():
        with urlopen(f"{BASE}/{family.lower()}/{file}", timeout=45) as response:
            data = response.read()
        if hashlib.sha256(data).hexdigest() != digest:
            raise ValueError(f"Unexpected upstream data for {name}")
        path.write_bytes(data)
    if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
        raise ValueError(f"Check cached source {path}")
    return path


def game_text():
    chars = set(range(32, 127))
    for script in Path("Assets/Scripts").rglob("*.cs"):
        for value in re.findall(r'"([^"\n]*)"', script.read_text(encoding="utf-8-sig")):
            chars.update(map(ord, value))
    chars.update(map(ord, Path("Assets/Resources/Title/Name.txt").read_text(encoding="utf-8-sig")))
    return {c for c in chars if c >= 32}


def build(family, weight, font_hash, license_hash, chars):
    ttf = source(family, family + "%5Bwght%5D.ttf", family + ".ttf", font_hash)
    license_text = source(family, "OFL.txt", family + "-OFL.txt", license_hash)
    font = TTFont(ttf, recalcTimestamp=False)
    jp = family == "NotoSansJP"
    if jp:
        # Keep kana and full-width punctuation in addition to the game's kanji.
        options = subset.Options()
        options.name_IDs = ["*"]
        options.name_languages = ["*"]
        sub = subset.Subsetter(options=options)
        sub.populate(unicodes=chars | set(range(0x3000, 0x3100)) | set(range(0xff01, 0xffa0)))
        sub.subset(font)
    instantiateVariableFont(font, {"wght": weight}, inplace=True)
    # These are static derivatives, each used as its own regular face in Unity.
    name = "SkyRace Japanese" if jp else "SkyRace Timing"
    for key, value in {1: name, 2: "Regular", 3: name + " " + str(weight),
                       4: name, 6: name.replace(" ", ""), 16: name, 17: "Regular"}.items():
        font["name"].removeNames(nameID=key)
        font["name"].setName(value, key, 3, 1, 0x409)
    font.save(FONTS / (family + ".ttf"))
    (NOTICES / (family + ".txt")).write_bytes(license_text.read_bytes())


def check(family, license_hash, chars):
    path = FONTS / (family + ".ttf")
    font = TTFont(path)
    cmap = font.getBestCmap()
    required = chars if family == "NotoSansJP" else {c for c in chars if c <= 255}
    missing = required - cmap.keys()
    if missing:
        raise ValueError(f"{family} missing {''.join(map(chr, sorted(missing)))}")
    widths = {font["hmtx"][cmap[c]][0] for c in range(48, 58)}
    if len(widths) != 1 or "fvar" in font:
        raise ValueError(f"{family} must have fixed-width digits and static outlines")
    if hashlib.sha256((NOTICES / (family + ".txt")).read_bytes()).hexdigest() != license_hash:
        raise ValueError(f"Missing or changed license for {family}")
    print(f"{family}: {len(cmap)} characters, {path.stat().st_size:,} bytes")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    chars = game_text()
    if not args.check:
        for directory in (CACHE, FONTS, NOTICES):
            directory.mkdir(parents=True, exist_ok=True)
        for item in SOURCES:
            build(*item, chars)
    for family, _, _, license_hash in SOURCES:
        check(family, license_hash, chars)
