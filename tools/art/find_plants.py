"""Botanical plates for Dice Kingdom's Basic Actions (2026-12-25).

    python find_plants.py OUT_DIR "slug=Latin name|Another name|=Exact Category" ...

The actions are plants (Hibernation an acorn, Dazzle a daisy), so each
wants an old botanical plate the way the animals got naturalists' ones.
No searching (Commons' search is often too busy, and noisy when it isn't):
the big sets of plates have predictable file names, and most plants have a
category of their illustrations, so this lists those. Same licences,
candidates.json and numbered sheet.jpg to pick from as find_paintings.py.
"""
import json
import sys
import time
from pathlib import Path

import find_paintings as fp

# Thomé's Flora, and Köhler's Medizinal-Pflanzen.
PREFIXES = ["Illustration {}", "{} - K"]
CATEGORIES = ["{} - botanical illustrations", "{} (illustrations)", "{} illustrations", "Illustrations of {}"]


def listings(name):
    if name.startswith("="):
        yield {"generator": "categorymembers", "gcmtitle": "Category:" + name[1:], "gcmtype": "file", "gcmlimit": 50}
        return
    for prefix in PREFIXES:
        yield {"generator": "allimages", "gaiprefix": prefix.format(name).replace(" ", "_"), "gailimit": 6}
    for category in CATEGORIES:
        yield {"generator": "categorymembers", "gcmtitle": "Category:" + category.format(name), "gcmtype": "file", "gcmlimit": 50}


def main():
    out_dir = Path(sys.argv[1])
    for arg in sys.argv[2:]:
        slug, _, rest = arg.partition("=")
        picks, seen = [], set()
        for name in rest.split("|"):
            for listing in listings(name):
                try:
                    found = fp.free_art(listing)
                except Exception as error:
                    print(f"  {slug} {listing}: {error}")
                    continue
                for c in found[:9]:
                    if c["title"] not in seen:
                        seen.add(c["title"])
                        picks.append(c)
                time.sleep(1.2)
        picks = picks[:20]
        folder = out_dir / slug
        folder.mkdir(parents=True, exist_ok=True)
        (folder / "candidates.json").write_text(json.dumps(picks, indent=1))
        if picks:
            fp.sheet(picks, folder / "sheet.jpg")
        print(f"{slug}: {len(picks)} found", flush=True)


if __name__ == "__main__":
    main()
