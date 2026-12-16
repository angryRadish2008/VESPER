"""Fix import settings of Kain's punch/death sprite sheets.

The punch/death sheets were imported with Pixels Per Unit 100 and bilinear
filtering, so Kain shrank (100 vs 16 PPU) and looked blurry during the takedown
and death animations. They were also sliced "automatically", so every frame had
a different size and pivot and the character jumped around.

This script edits the .meta files directly:
  * PPU 16, point filter, no compression, full-rect mesh (same as walk/idle);
  * every sheet is re-sliced into an even grid (image width / frame count);
  * each frame gets a custom pivot at Kain's body centre, 8 px above his feet
    (the same place as the centre pivot of the walk/idle frames), so the
    character stays in place when the animation switches.

Run from the repo root:  python3 Tools/ContentGen/fix_player_sheets.py
"""
import os
import re

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BASE = os.path.join(ROOT, "Assets", "Character", "Main")

# file -> (frame count, body centre x in px from the frame's left edge, feet height in px from the bottom)
SHEETS = {
    "Punch/Character_side_punch-Sheet4.png": (4, 6.5, 0),
    "Punch/Character_side-left_punch-Sheet4.png": (4, 13.5, 0),
    "Punch/Character_down_punch-Sheet4.png": (4, 6.0, 2),
    "Punch/Character_up_punch-Sheet4.png": (4, 6.0, 0),
    "Death/Character_side_death1-Sheet6.png": (6, 6.0, 0),
    "Death/Character_side-left_death1-Sheet6.png": (6, 15.0, 0),
}
FEET_TO_PIVOT = 8  # px between the feet and the pivot (walk/idle frames: centre pivot, 16-17 px tall)


def fix_common(text):
    text = re.sub(r"(\n    filterMode: )\d+", r"\g<1>0", text)
    text = re.sub(r"(\n  spritePixelsToUnits: )[\d.]+", r"\g<1>16", text)
    text = re.sub(r"(\n    textureCompression: )\d+", r"\g<1>0", text)
    text = re.sub(r"(\n  spriteMeshType: )\d+", r"\g<1>0", text)
    return text


def fix_slices(text, width, height, frames, centre_x, feet):
    frame_w = width // frames
    pivot_x = round(centre_x / frame_w, 4)
    pivot_y = round((feet + FEET_TO_PIVOT) / height, 4)
    head, _, rest = text.partition("  spriteSheet:\n")
    parts = re.split(r"(?=\n    - serializedVersion: 2\n      name: )", rest)
    sprites = [p for p in parts if p.startswith("\n    - serializedVersion: 2\n      name: ")]
    if len(sprites) != frames:
        raise SystemExit("unexpected sprite count %d != %d" % (len(sprites), frames))
    out = []
    for part in parts:
        if part in sprites:
            index = sprites.index(part)
            part = re.sub(
                r"rect:\n        serializedVersion: 2\n        x: [\d.]+\n        y: [\d.]+\n        width: [\d.]+\n        height: [\d.]+",
                "rect:\n        serializedVersion: 2\n        x: %d\n        y: 0\n        width: %d\n        height: %d"
                % (index * frame_w, frame_w, height),
                part, count=1)
            part = re.sub(r"\n      alignment: \d+", "\n      alignment: 9", part, count=1)
            part = re.sub(r"\n      pivot: \{x: [^,]+, y: [^}]+\}",
                          "\n      pivot: {x: %s, y: %s}" % (pivot_x, pivot_y), part, count=1)
        out.append(part)
    return head + "  spriteSheet:\n" + "".join(out)


def main():
    for folder in ("Punch", "Death"):
        for name in sorted(os.listdir(os.path.join(BASE, folder))):
            if not name.endswith(".png.meta"):
                continue
            rel = folder + "/" + name[:-5]
            meta_path = os.path.join(BASE, folder, name)
            with open(meta_path, encoding="utf-8") as f:
                text = f.read()
            new = fix_common(text)
            if rel in SHEETS:
                frames, centre_x, feet = SHEETS[rel]
                width, height = Image.open(os.path.join(BASE, rel)).size
                new = fix_slices(new, width, height, frames, centre_x, feet)
            if new != text:
                with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
                    f.write(new)
                print("fixed", rel)


if __name__ == "__main__":
    main()
