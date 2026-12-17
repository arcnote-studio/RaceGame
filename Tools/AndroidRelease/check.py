"""Offline checks only. No Unity project edits, package installation or store traffic."""
from pathlib import Path
import argparse
import hashlib
import os
import re
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
RUNTIME = ROOT / "Assets/Scripts"


def exercise(tmp, editor):
    mono = editor / "Data/MonoBleedingEdge"
    exe = str(tmp / "Offline.exe")
    subprocess.run([mono / "bin/mono.exe", mono / "lib/mono/4.5/csc.exe", "-nologo",
                    "-out:" + exe, ROOT / "Assets/Scripts/ResultExit.cs", RUNTIME / "AdRemoval.cs",
                    HERE / "Tests/Offline.cs"], check=True)
    subprocess.run([mono / "bin/mono.exe", exe], check=True)


def stage():
    scripts = RUNTIME
    menus = (scripts / "RaceHUD.Menus.cs").read_text(encoding="utf-8-sig")
    draw = menus.split("void DrawResults()", 1)[1]
    if draw.index("game.ResultsPainted();") > draw.index("if (game.Practice)"):
        raise AssertionError("Practice results bypassed the result exit hook")
    bootstrap = (scripts / "GameBootstrap.cs").read_text(encoding="utf-8-sig")
    if re.search(r"resultExit\.(Presented|Leave)\([^;]*\bPractice\b", bootstrap):
        raise AssertionError("Practice must use the same preload and exit checks as every race")
    ads = (HERE / "RaceAds.java").read_text(encoding="utf-8")
    assert "AndroidRaceAds.Preload()" in bootstrap and "AndroidRaceAds.TryShow" in bootstrap
    assert "RaceSales.CanAdvertise" in bootstrap and "DrawStore()" in (scripts / "RaceHUD.Options.cs").read_text()
    assert ads.count("current.show(a)") == 1 and "consent.canRequestAds()" in ads
    billing = (HERE / "RaceBilling.java").read_text(encoding="utf-8")
    assert "RaceBilling.free()" in ads and "MAX_AD_CONTENT_RATING_G" in ads
    assert 'putString("npa", "1")' in ads and "AgeRestrictedTreatment.CHILD" in ads
    assert "550000000L" in billing and '"remove_ads"' in billing and "consumeAsync" not in billing
    assert "valid(p)" in billing and "client.acknowledgePurchase" in billing
    print("PASS: Android result hooks, gated demo ads and Play purchase controls")


def font_check(tmp):
    # Require cached, hash-checked sources. RaceFonts must not fetch anything during this test.
    sys.path.insert(0, str(ROOT / "Tools"))
    sys.dont_write_bytecode = True
    import RaceFonts as fonts
    chars = fonts.game_text()
    fonts.FONTS = fonts.NOTICES = tmp
    for family, weight, digest, license_digest in fonts.SOURCES:
        for file, expected in [(family + ".ttf", digest), (family + "-OFL.txt", license_digest)]:
            path = fonts.CACHE / file
            if not path.is_file() or hashlib.sha256(path.read_bytes()).hexdigest() != expected:
                raise ValueError(f"Required cached font source missing or modified: {path}")
        fonts.build(family, weight, digest, license_digest, chars)
        fonts.check(family, license_digest, chars)
    print("PASS: Japanese store labels and yen price in font subset")


def main():
    os.chdir(ROOT)
    version = Path("ProjectSettings/ProjectVersion.txt").read_text().splitlines()[0].split()[-1]
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--editor", type=Path, default=Path("C:/Program Files/Unity/Hub/Editor") / version / "Editor")
    cli.add_argument("--fonts", action="store_true", help="Check glyphs using the local font cache")
    options = cli.parse_args()
    with tempfile.TemporaryDirectory() as folder:
        tmp = Path(folder)
        stage()
        exercise(tmp, options.editor)
        if options.fonts:
            font_check(tmp)


if __name__ == "__main__":
    main()
