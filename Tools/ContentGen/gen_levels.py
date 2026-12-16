"""VESPER level generator: three church locations built from the RF Castle tileset.

For every act it writes to Assets/Art/Generated/Levels/:
  actN_back.png   floor, wall faces, wall caps, floor shadows  (drawn under the characters)
  actN_front.png  wall tops (black with stone borders)         (drawn over the characters)
  actN.json       size, logic grid (gameplay symbols), wall colliders, props, lights
and a preview (props + approximate lighting) to Docs/Levels/actN_preview.png.

The Unity side (Assets/Editor/VesperLevelBuilder.cs) reads the JSON and builds the scene:
sprites, colliders, props, lights, enemies, levers, notes and so on.

Run from the repo root:  python3 Tools/ContentGen/gen_levels.py

Coordinates: cell (x, y), x to the right, y DOWN (row number), 16 px per cell.
Logic symbols (same as the old ASCII maps):
  P player start      1-9 cultists       a-i their patrol points     C cult leader
  L lever             K key              N note                      T thought zone
  H hiding spot       B battery          D locked door cells         X exit to next scene
  A altar (ending)     S ceremonial cultist (act III: stands still, faces the aisle, cannot be killed)
"""
import json
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RF_MAIN = os.path.join(ROOT, "Assets", "RF Castle", "Sliced", "mainlevbuild.png")
RF_DECO = os.path.join(ROOT, "Assets", "RF Castle", "Sliced", "decorative.png")
PROPS_DIR = os.path.join(ROOT, "Assets", "Art", "Generated", "Props")
SPRITES_DIR = os.path.join(ROOT, "Assets", "Art", "Generated", "Sprites")
OUT_DIR = os.path.join(ROOT, "Assets", "Art", "Generated", "Levels")
PREVIEW_DIR = os.path.join(ROOT, "Docs", "Levels")
T = 16

WALL, FLOOR = "#", "."
TOP, CAP, FACE = "top", "cap", "face"

# --------------------------------------------------------------------------------------
# Tileset pieces
# --------------------------------------------------------------------------------------
_main = np.asarray(Image.open(RF_MAIN).convert("RGBA"))
_deco = np.asarray(Image.open(RF_DECO).convert("RGBA"))


def tile(cx, cy, sheet=None):
    sheet = _main if sheet is None else sheet
    return sheet[cy * T:(cy + 1) * T, cx * T:(cx + 1) * T].copy()


def region(cx0, cy0, cx1, cy1, sheet=None):
    """Cells cx0..cx1, cy0..cy1 inclusive."""
    sheet = _main if sheet is None else sheet
    return sheet[cy0 * T:(cy1 + 1) * T, cx0 * T:(cx1 + 1) * T].copy()


BLACK = np.array([7, 7, 7, 255], np.uint8)
CAP_TILES = [tile(9, 7), tile(10, 7), tile(11, 7)]
FACE_ROWS = {  # distance from the floor -> RF row of the face (period 3 columns 9..11)
    1: [tile(9, 10), tile(10, 10), tile(11, 10)],
    2: [tile(9, 9), tile(10, 9), tile(11, 9)],
    3: [tile(9, 8), tile(10, 8), tile(11, 8)],
}
# Border strips of the black wall tops (taken from the RF "room top" piece)
STRIP_N = [tile(8, 0)[:8], tile(9, 0)[:8], tile(10, 0)[:8]]           # 8 rows, border on top
STRIP_W = [tile(6, 1)[:, :8], tile(6, 2)[:, :8], tile(6, 3)[:, :8]]   # 8 cols, border on the left
STRIP_E = [s[:, ::-1] for s in STRIP_W]
STRIP_S = [s[::-1] for s in STRIP_N]
CORNER_NW = tile(6, 0)[:8, :8]

FLOORS = {  # name -> (cx0, cy0, size in cells) tileable square from mainlevbuild.png
    "teal": (0, 22, 4),
    "brown": (8, 22, 4),
    "teal_stain": (0, 27, 8),
    "brown_stain": (8, 27, 8),
    "slab_red": (0, 40, 4),
    "slab_dark": (4, 40, 4),
    "slab_olive": (8, 40, 4),
    "slab_black": (12, 40, 4),
}


def floor_tile(name, x, y):
    if name == "carpet":
        return None
    cx0, cy0, n = FLOORS[name]
    return tile(cx0 + x % n, cy0 + y % n)


def paste(dst, src, x, y):
    """Alpha-composite src (h, w, 4 uint8) onto dst at pixel (x, y)."""
    h, w = src.shape[:2]
    x0, y0 = max(0, x), max(0, y)
    x1, y1 = min(dst.shape[1], x + w), min(dst.shape[0], y + h)
    if x0 >= x1 or y0 >= y1:
        return
    s = src[y0 - y:y1 - y, x0 - x:x1 - x].astype(np.float32)
    d = dst[y0:y1, x0:x1].astype(np.float32)
    a = s[..., 3:4] / 255.0
    out = s * a + d * (1 - a)
    out[..., 3:4] = np.maximum(d[..., 3:4], s[..., 3:4])
    dst[y0:y1, x0:x1] = out.astype(np.uint8)


def darken(img, x0, y0, x1, y1, amount):
    img[y0:y1, x0:x1, :3] = (img[y0:y1, x0:x1, :3].astype(np.float32) * (1 - amount)).astype(np.uint8)


# --------------------------------------------------------------------------------------
# Level description
# --------------------------------------------------------------------------------------
class Level:
    def __init__(self, name, w, h, face_h, floor, ambient):
        self.name, self.w, self.h, self.face_h = name, w, h, face_h
        self.default_floor = floor
        self.ambient = ambient          # (r, g, b, global intensity) for the Unity global light
        self.terrain = [[WALL] * w for _ in range(h)]
        self.floor = [[None] * w for _ in range(h)]
        self.logic = [[None] * w for _ in range(h)]
        self.props = []
        self.lights = []
        self.rooms = []
        self.hiding_sprite = "crates_wide"   # what a hiding spot (H) looks like in this act
        self.facings = {}                     # cultist digit -> (dx, dy) when he has no patrol route
        self.ids = {}                         # (x, y) of a note / thought -> its text id
        self.arena = None                     # boss fight area (x0, y0, x1, y1) in cells, act III

    # --- terrain ---
    def carve(self, x0, y0, x1, y1, floor=None):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.terrain[y][x] = FLOOR
                self.floor[y][x] = floor or self.default_floor

    def room(self, name, x0, y0, x1, y1, floor=None, light=0.75, color=(1.0, 0.78, 0.55)):
        """Room interior x0..x1, y0..y1 (inclusive). A soft light in the centre; the edges stay dark."""
        self.carve(x0, y0, x1, y1, floor)
        self.rooms.append((name, x0, y0, x1, y1))
        if light > 0:
            cx, cy = (x0 + x1 + 1) / 2.0, (y0 + y1 + 1) / 2.0
            radius = 0.42 * math.hypot(x1 - x0 + 1, y1 - y0 + 1)
            self.light(cx, cy, radius, light, color, flicker=False, kind="room")

    def paint(self, x0, y0, x1, y1, floor):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                if self.terrain[y][x] == FLOOR:
                    self.floor[y][x] = floor

    def is_floor(self, x, y):
        return 0 <= x < self.w and 0 <= y < self.h and self.terrain[y][x] == FLOOR

    # --- gameplay ---
    def put(self, ch, x, y):
        if not self.is_floor(x, y):
            raise SystemExit("%s: '%s' at (%d,%d) is not on the floor" % (self.name, ch, x, y))
        if self.logic[y][x] is not None:
            raise SystemExit("%s: '%s' at (%d,%d) overlaps '%s'" % (self.name, ch, x, y, self.logic[y][x]))
        self.logic[y][x] = ch

    def note(self, x, y, note_id):
        """Note (N) with its text id from StoryTexts.Notes."""
        self.put("N", x, y)
        self.ids[(x, y)] = note_id

    def thought(self, x, y, thought_id):
        """Thought zone (T) with its id from StoryTexts.Thoughts."""
        self.put("T", x, y)
        self.ids[(x, y)] = thought_id

    def put_run(self, ch, x0, x1, y):
        for x in range(x0, x1 + 1):
            self.put(ch, x, y)

    # --- dressing ---
    def prop(self, name, x, y, flip=False, layer=None):
        """Bottom-centre of the sprite at cell coords (x, y) = bottom edge of cell row y-1... i.e.
        x, y are in cells measured from the map's top-left corner (floats allowed).
        layer: override PROP_INFO's layer. "overhead" = drawn above the characters, no collider
        (the player walks under it, e.g. corridor columns)."""
        self.props.append({"sprite": name, "x": float(x), "y": float(y), "flip": bool(flip), "layer": layer})

    def light(self, x, y, radius, intensity, color, flicker=False, kind="point"):
        self.lights.append({"x": float(x), "y": float(y), "radius": float(radius), "intensity": float(intensity),
                            "color": [float(c) for c in color], "flicker": bool(flicker), "kind": kind})


# --------------------------------------------------------------------------------------
# Wall classification and rendering
# --------------------------------------------------------------------------------------
def classify(level):
    """Role of every wall cell: face (with height index), cap or top."""
    role = [[None] * level.w for _ in range(level.h)]
    for y in range(level.h):
        for x in range(level.w):
            if level.terrain[y][x] != WALL:
                continue
            d = 0
            yy = y
            while yy < level.h and level.terrain[yy][x] == WALL:
                yy += 1
                d += 1
            reaches_floor = yy < level.h and level.terrain[yy][x] == FLOOR
            if reaches_floor and d <= level.face_h:
                role[y][x] = (FACE, d)
            elif reaches_floor and d == level.face_h + 1:
                role[y][x] = (CAP, 0)
            else:
                role[y][x] = (TOP, 0)
    return role


def is_top(role, level, x, y):
    if not (0 <= x < level.w and 0 <= y < level.h):
        return True
    r = role[y][x]
    return r is not None and r[0] == TOP


def render(level, role):
    W, H = level.w * T, level.h * T
    back = np.zeros((H, W, 4), np.uint8)
    front = np.zeros((H, W, 4), np.uint8)

    # floors
    for y in range(level.h):
        for x in range(level.w):
            if level.terrain[y][x] != FLOOR:
                continue
            name = level.floor[y][x]
            if name == "carpet":
                back[y * T:(y + 1) * T, x * T:(x + 1) * T] = carpet_tile(level, x, y)
            else:
                back[y * T:(y + 1) * T, x * T:(x + 1) * T] = floor_tile(name, x, y)

    # faces and caps
    for y in range(level.h):
        for x in range(level.w):
            r = role[y][x]
            if r is None or r[0] == TOP:
                continue
            if r[0] == FACE:
                rows = FACE_ROWS[min(r[1], 3)] if level.face_h >= 3 else FACE_ROWS[1 if r[1] == 1 else 2]
                piece = rows[x % 3]
            else:
                piece = CAP_TILES[x % 3]
            back[y * T:(y + 1) * T, x * T:(x + 1) * T] = piece

    # shadows: under the faces and along the side walls
    for y in range(level.h):
        for x in range(level.w):
            if level.terrain[y][x] != FLOOR:
                continue
            px, py = x * T, y * T
            if y > 0 and role[y - 1][x] is not None:
                for i in range(6):
                    darken(back, px, py + i, px + T, py + i + 1, 0.55 * (1 - i / 6.0))
            if x > 0 and level.terrain[y][x - 1] == WALL:
                for i in range(3):
                    darken(back, px + i, py, px + i + 1, py + T, 0.35 * (1 - i / 3.0))
            if x < level.w - 1 and level.terrain[y][x + 1] == WALL:
                for i in range(3):
                    darken(back, px + T - 1 - i, py, px + T - i, py + T, 0.35 * (1 - i / 3.0))

    # wall tops (front layer): black, with a stone border towards anything that is not a top
    for y in range(level.h):
        for x in range(level.w):
            if not is_top(role, level, x, y):
                continue
            cell = np.empty((T, T, 4), np.uint8)
            cell[:] = BLACK
            open_n = not is_top(role, level, x, y - 1)
            open_s = not is_top(role, level, x, y + 1) and not (y + 1 < level.h and role[y + 1][x] is not None
                                                                and role[y + 1][x][0] == CAP)
            open_w = not is_top(role, level, x - 1, y)
            open_e = not is_top(role, level, x + 1, y)
            if open_n:
                paste(cell, STRIP_N[x % 3], 0, 0)
            if open_s:
                paste(cell, STRIP_S[x % 3], 0, T - 8)
            if open_w:
                paste(cell, STRIP_W[y % 3], 0, 0)
            if open_e:
                paste(cell, STRIP_E[y % 3], T - 8, 0)
            if open_n and open_w:
                paste(cell, CORNER_NW, 0, 0)
            # inner corners
            for dx, dy, cx, cy in ((-1, -1, 0, 0), (1, -1, T - 5, 0), (-1, 1, 0, T - 5), (1, 1, T - 5, T - 5)):
                if not is_top(role, level, x + dx, y + dy) and is_top(role, level, x + dx, y) \
                        and is_top(role, level, x, y + dy):
                    cell[cy:cy + 5, cx:cx + 5] = STRIP_N[0][2:7, 4:9]
            front[y * T:(y + 1) * T, x * T:(x + 1) * T] = cell
    return back, front


def carpet_tile(level, x, y):
    """Deep red runner with a gold-ish border where the carpet ends."""
    rng = random.Random(x * 7919 + y * 104729)
    c = np.zeros((T, T, 4), np.uint8)
    base = np.array([70, 14, 18, 255], np.uint8)
    c[:] = base
    for _ in range(10):
        px, py = rng.randrange(T), rng.randrange(T)
        c[py, px, :3] = [58, 10, 14] if rng.random() < 0.6 else [86, 22, 24]
    # diamond pattern
    for i in range(T):
        j = (i + (y * T)) % 8
        c[i, (x * T + j) % T, :3] = [92, 26, 26]
    def carpet(xx, yy):
        return level.is_floor(xx, yy) and level.floor[yy][xx] == "carpet"
    gold, dark = [128, 96, 44], [40, 8, 10]
    if not carpet(x - 1, y):
        c[:, 0:2, :3] = dark
        c[:, 2:4, :3] = gold
    if not carpet(x + 1, y):
        c[:, T - 2:T, :3] = dark
        c[:, T - 4:T - 2, :3] = gold
    if not carpet(x, y - 1):
        c[0:2, :, :3] = dark
        c[2:4, :, :3] = gold
    if not carpet(x, y + 1):
        c[T - 2:T, :, :3] = dark
        c[T - 4:T - 2, :, :3] = gold
    return c


# --------------------------------------------------------------------------------------
# Props
# --------------------------------------------------------------------------------------
# Extra props cropped from the RF tileset (written to Assets/Art/Generated/Props)
RF_PROPS = {
    # name: (sheet, cx0, cy0, cx1, cy1)
    "rf_column": ("main", 3, 7, 3, 11),          # freestanding column (without the black ceiling cell)
    "rf_column_b": ("main", 18, 7, 18, 11),
    "rf_pillar": ("main", 23, 7, 24, 11),
    "rf_pillar_ruined": ("main", 28, 27, 29, 31),
    "rf_window": ("main", 20, 7, 21, 10),
    "rf_window_b": ("main", 0, 7, 1, 10),
    "rf_rose_window": ("main", 26, 5, 30, 10),
    "rf_door_gothic": ("main", 3, 2, 4, 4),
    "rf_door_ornate": ("main", 17, 2, 18, 4),
    "rf_arch_stairs": ("main", 26, 13, 30, 18),
    "rf_planks": ("main", 26, 33, 29, 34),
    "rf_banner_red": ("deco", 5, 1, 6, 3),
    "rf_banner_red_big": ("deco", 1, 1, 3, 3),
    "rf_banner_red_small": ("deco", 7, 1, 8, 3),
    "rf_banner_teal": ("deco", 5, 4, 6, 6),
    "rf_vase": ("deco", 3, 9, 3, 9),
    "rf_vase_small": ("deco", 2, 9, 2, 9),
    "rf_barrel": ("deco", 5, 8, 5, 9),
    "rf_barrel_small": ("deco", 7, 9, 8, 9),
    "rf_candelabra": ("deco", 27, 5, 27, 6),
    "rf_candles": ("deco", 28, 6, 28, 6),
    "rf_books": ("deco", 28, 1, 29, 1),
}

# How each prop behaves in the game.
#   layer: wall (hangs on a wall face), floor (flat decal), object (stands on the floor, sorted by Y);
#          a placement can override it with "overhead" (above the characters, no collider)
#   solid: collider (width, height) in cells at the bottom of the sprite, or None
#   light: (dy above the bottom in cells, radius, intensity, (r, g, b), flicker)
WARM, FIRE, CANDLE, COLD = (1.0, 0.72, 0.42), (1.0, 0.55, 0.25), (1.0, 0.8, 0.5), (0.55, 0.65, 1.0)
PROP_INFO = {
    "pew": ("object", (2.8, 0.7), None),
    "pew_broken": ("object", (2.8, 0.7), None),
    "cross_stand": ("object", (0.6, 0.4), None),
    "cross_wall": ("wall", None, None),
    "cross_inverted_wall": ("wall", None, None),
    "crate": ("object", (0.9, 0.6), None),
    "crate_stack": ("object", (0.9, 0.6), None),
    "crates_wide": ("object", (1.8, 0.7), None),
    "sack": ("object", (0.7, 0.5), None),
    "coffin": ("object", (0.9, 1.6), None),
    "coffin_open": ("object", (0.9, 1.6), None),
    "lectern": ("object", (0.7, 0.4), None),
    "bookshelf": ("wall", None, None),
    "table": ("object", (1.8, 0.7), (1.1, 2.5, 0.6, CANDLE, True)),
    "cage": ("object", (0.9, 0.6), None),
    "chains_wall": ("wall", None, None),
    "bones": ("floor", None, None),
    "skull": ("object", None, (0.5, 1.8, 0.45, CANDLE, True)),
    "blood_stain": ("floor", None, None),
    "ritual_circle": ("floor", None, None),
    "altar_big": ("object", (3.6, 1.0), (1.8, 6.5, 1.1, WARM, True)),
    "statue_hooded": ("object", (0.8, 0.5), None),
    "brazier": ("object", (0.7, 0.5), (1.2, 5.0, 1.15, FIRE, True)),
    "candle_stand": ("object", (0.5, 0.3), (1.6, 3.8, 0.9, CANDLE, True)),
    "gate_closed": ("wall", None, None),
    "gate_open": ("wall", None, None),
    "door_closed": ("wall", None, None),
    "door_open": ("wall", None, None),
    "stairs_up": ("floor", None, None),
    "trapdoor": ("floor", None, None),
    "candle": ("object", None, (0.5, 2.6, 0.75, CANDLE, True)),
    "poster": ("wall", None, None),
    "rf_column": ("object", (0.9, 0.7), None),
    "rf_column_b": ("object", (0.9, 0.7), None),
    "rf_pillar": ("object", (1.8, 0.9), None),
    "rf_pillar_ruined": ("object", (1.6, 0.8), None),
    "rf_window": ("wall", None, None),
    "rf_window_b": ("wall", None, None),
    "rf_rose_window": ("wall", None, None),
    "rf_door_gothic": ("wall", None, None),
    "rf_door_ornate": ("wall", None, None),
    "rf_arch_stairs": ("wall", None, None),
    "rf_planks": ("floor", None, None),
    "rf_banner_red": ("wall", None, None),
    "rf_banner_red_big": ("wall", None, None),
    "rf_banner_red_small": ("wall", None, None),
    "rf_banner_teal": ("wall", None, None),
    "rf_vase": ("object", (0.6, 0.4), None),
    "rf_vase_small": ("object", (0.5, 0.3), None),
    "rf_barrel": ("object", (0.8, 0.6), None),
    "rf_barrel_small": ("object", (0.7, 0.5), None),
    "rf_candelabra": ("object", (0.4, 0.3), (1.6, 3.6, 0.85, CANDLE, True)),
    "rf_candles": ("floor", None, (0.4, 2.4, 0.7, CANDLE, True)),
    "rf_books": ("floor", None, None),
}


def crop_alpha(arr):
    ys, xs = np.nonzero(arr[..., 3] > 0)
    if len(xs) == 0:
        return arr
    return arr[ys.min():ys.max() + 1, xs.min():xs.max() + 1]


def export_rf_props():
    os.makedirs(PROPS_DIR, exist_ok=True)
    for name, (sheet, cx0, cy0, cx1, cy1) in RF_PROPS.items():
        arr = region(cx0, cy0, cx1, cy1, _main if sheet == "main" else _deco)
        if name not in ("rf_window", "rf_window_b", "rf_rose_window", "rf_door_gothic", "rf_door_ornate",
                        "rf_arch_stairs", "rf_column", "rf_column_b"):
            arr = crop_alpha(arr)   # loose props: trim; wall pieces keep their cell-aligned size
        arr = arr.copy()
        arr[..., 3] = np.where(arr[..., 3] > 0, 255, 0)
        Image.fromarray(arr, "RGBA").save(os.path.join(PROPS_DIR, name + ".png"))


_prop_cache = {}


def prop_info(p):
    """PROP_INFO entry with the per-placement layer override applied."""
    layer, solid, light = PROP_INFO[p["sprite"]]
    if p.get("layer"):
        layer = p["layer"]
        if layer == "overhead":
            solid = None
    return layer, solid, light


def prop_image(name):
    if name not in _prop_cache:
        for folder in (PROPS_DIR, SPRITES_DIR):
            path = os.path.join(folder, name + ".png")
            if os.path.exists(path):
                _prop_cache[name] = np.asarray(Image.open(path).convert("RGBA"))
                break
        else:
            raise SystemExit("prop sprite not found: " + name)
    return _prop_cache[name]


def prop_folder(name):
    return "Props" if os.path.exists(os.path.join(PROPS_DIR, name + ".png")) else "Sprites"


# --------------------------------------------------------------------------------------
# Output
# --------------------------------------------------------------------------------------
def wall_rectangles(level):
    """Solid wall cells near the floor, merged into rectangles (x, y, w, h) in cells."""
    near = [[False] * level.w for _ in range(level.h)]
    for y in range(level.h):
        for x in range(level.w):
            if level.terrain[y][x] != WALL:
                continue
            for dy in range(-2, 3):
                for dx in range(-2, 3):
                    if level.is_floor(x + dx, y + dy):
                        near[y][x] = True
    used = [[False] * level.w for _ in range(level.h)]
    rects = []
    for y in range(level.h):
        for x in range(level.w):
            if not near[y][x] or used[y][x]:
                continue
            w = 0
            while x + w < level.w and near[y][x + w] and not used[y][x + w]:
                w += 1
            h = 1
            while y + h < level.h and all(near[y + h][x + i] and not used[y + h][x + i] for i in range(w)):
                h += 1
            for yy in range(y, y + h):
                for xx in range(x, x + w):
                    used[yy][xx] = True
            rects.append([x, y, w, h])
    return rects


def logic_rows(level):
    rows = []
    for y in range(level.h):
        row = []
        for x in range(level.w):
            if level.logic[y][x]:
                row.append(level.logic[y][x])
            else:
                row.append("." if level.terrain[y][x] == FLOOR else "#")
        rows.append("".join(row))
    return rows


def prop_records(level):
    out = []
    for p in level.props:
        layer, solid, light = prop_info(p)
        img = prop_image(p["sprite"])
        rec = {"sprite": p["sprite"], "folder": prop_folder(p["sprite"]), "x": p["x"], "y": p["y"],
               "flip": p["flip"], "layer": layer, "width": img.shape[1] / T, "height": img.shape[0] / T}
        if solid:
            rec["solidWidth"], rec["solidHeight"] = solid
        out.append(rec)
        if light:
            dy, radius, intensity, color, flicker = light
            level.light(p["x"], p["y"] - dy, radius, intensity, color, flicker, kind="prop")
    return out


def validate(level, role):
    problems = []
    # faces must not have floor right above them (wall too thin to show cap + faces)
    for y in range(level.h):
        for x in range(level.w):
            r = role[y][x]
            if r and r[0] in (FACE, CAP) and level.is_floor(x, y - 1):
                problems.append("thin wall at (%d,%d)" % (x, y))
    # patrol routes: straight lines between consecutive points must stay on the floor
    for d in "123456789":
        pts = [(x, y) for y in range(level.h) for x in range(level.w) if level.logic[y][x] == d]
        if not pts:
            continue
        letter = chr(ord("a") + int(d) - 1)
        pts += [(x, y) for y in range(level.h) for x in range(level.w) if level.logic[y][x] == letter]
        route = sort_loop(pts) if len(pts) >= 3 else pts
        for i in range(len(route) if len(route) > 2 else len(route) - 1):
            a, b = route[i], route[(i + 1) % len(route)]
            if not line_clear(level, a, b):
                problems.append("patrol %s blocked between %s and %s" % (d, a, b))
    return problems


def sort_loop(pts):
    """Same as VesperLevelBuilder.SortIntoLoop: sort by angle around the centroid, start at pts[0]."""
    cx = sum(p[0] for p in pts) / len(pts)
    cy = sum(-p[1] for p in pts) / len(pts)
    s = sorted(pts, key=lambda p: math.atan2(-p[1] - cy, p[0] - cx))
    i = s.index(pts[0])
    return s[i:] + s[:i]


def line_clear(level, a, b):
    steps = int(max(abs(b[0] - a[0]), abs(b[1] - a[1])) * 4) + 1
    for i in range(steps + 1):
        t = i / steps
        x = a[0] + 0.5 + (b[0] - a[0]) * t
        y = a[1] + 0.5 + (b[1] - a[1]) * t
        for ox, oy in ((-0.35, -0.35), (0.35, -0.35), (-0.35, 0.35), (0.35, 0.35)):
            if not level.is_floor(int(math.floor(x + ox)), int(math.floor(y + oy))):
                return False
        for p in level.props:
            info = prop_info(p)
            if info[1]:
                w, h = info[1]
                if abs(x - p["x"]) < w / 2 + 0.35 and p["y"] - h - 0.35 < y < p["y"] + 0.35:
                    return False
    return True


def compose_preview(level, back, front, props, lit):
    W, H = back.shape[1], back.shape[0]
    img = back.copy()
    order = {"wall": 0, "floor": 1, "object": 2, "overhead": 3}
    for p in sorted(props, key=lambda r: (order[r["layer"]], r["y"])):
        if p["layer"] in ("object", "overhead"):
            continue
        draw_prop(img, p)
    for p in sorted([r for r in props if r["layer"] == "object"], key=lambda r: r["y"]):
        draw_prop(img, p)
    # overhead pieces (corridor columns) are drawn above the characters
    for p in sorted([r for r in props if r["layer"] == "overhead"], key=lambda r: r["y"]):
        draw_prop(img, p)
    # gameplay markers
    marks = {"P": (80, 220, 255), "L": (255, 200, 40), "K": (255, 230, 60), "N": (235, 235, 210), "T": (180, 120, 255),
             "H": (60, 200, 120), "B": (90, 255, 140), "D": (255, 120, 40), "X": (255, 60, 220), "A": (255, 40, 40),
             "C": (255, 0, 0), "S": (200, 120, 255)}
    pil = Image.fromarray(img, "RGBA")
    d = ImageDraw.Draw(pil)
    for y in range(level.h):
        for x in range(level.w):
            ch = level.logic[y][x]
            if not ch:
                continue
            cx, cy = x * T + 8, y * T + 8
            if ch.isdigit():
                d.ellipse([cx - 6, cy - 6, cx + 6, cy + 6], outline=(255, 40, 40, 255), width=2)
                d.text((cx - 3, cy - 6), ch, fill=(255, 80, 80, 255))
            elif ch in "abcdefghi":
                d.rectangle([cx - 2, cy - 2, cx + 2, cy + 2], fill=(255, 80, 80, 255))
            elif ch in marks:
                col = marks[ch] + (255,)
                d.rectangle([cx - 5, cy - 5, cx + 5, cy + 5], outline=col, width=2)
                d.text((cx - 3, cy - 6), ch, fill=col)
    img = np.asarray(pil).copy()
    paste(img, front, 0, 0)
    if lit:
        light = np.full((H, W), level.ambient[3] * 0.9 + 0.04, np.float32)
        ys, xs = np.mgrid[0:H, 0:W]
        for L in level.lights:
            lx, ly, r = L["x"] * T, L["y"] * T, L["radius"] * T
            dist = np.sqrt((xs - lx) ** 2 + (ys - ly) ** 2)
            light += L["intensity"] * np.clip(1 - dist / r, 0, 1) ** 1.6
        img = img.astype(np.float32)
        img[..., :3] *= np.clip(light, 0, 1.4)[..., None]
        img = np.clip(img, 0, 255).astype(np.uint8)
    return img


def draw_prop(img, p):
    arr = prop_image(p["sprite"])
    if p["flip"]:
        arr = arr[:, ::-1]
    x = int(round(p["x"] * T - arr.shape[1] / 2))
    y = int(round(p["y"] * T - arr.shape[0]))
    paste(img, arr, x, y)


def clear_front_under_wall_props(front, props):
    """Tall wall pieces (rose window, stained glass) reach up into the black wall tops:
    cut the tops out under them so the piece is visible."""
    for p in props:
        if p["layer"] != "wall":
            continue
        arr = prop_image(p["sprite"])
        if p["flip"]:
            arr = arr[:, ::-1]
        x = int(round(p["x"] * T - arr.shape[1] / 2))
        y = int(round(p["y"] * T - arr.shape[0]))
        h, w = arr.shape[:2]
        x0, y0, x1, y1 = max(0, x), max(0, y), min(front.shape[1], x + w), min(front.shape[0], y + h)
        mask = arr[y0 - y:y1 - y, x0 - x:x1 - x, 3] > 0
        front[y0:y1, x0:x1][mask] = 0


def write_level(level, number):
    role = classify(level)
    back, front = render(level, role)
    props = prop_records(level)
    clear_front_under_wall_props(front, props)
    problems = validate(level, role)
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    Image.fromarray(back, "RGBA").save(os.path.join(OUT_DIR, "act%d_back.png" % number))
    Image.fromarray(front, "RGBA").save(os.path.join(OUT_DIR, "act%d_front.png" % number))
    data = {
        "name": level.name, "width": level.w, "height": level.h,
        "ambient": list(level.ambient),
        "hidingSprite": level.hiding_sprite,
        "facings": [{"enemy": k, "x": v[0], "y": v[1]} for k, v in sorted(level.facings.items())],
        "notes": [{"x": x, "y": y, "id": i} for (x, y), i in sorted(level.ids.items(), key=lambda kv: (kv[0][1], kv[0][0]))
                  if level.logic[y][x] == "N"],
        "thoughts": [{"x": x, "y": y, "id": i} for (x, y), i in sorted(level.ids.items(), key=lambda kv: (kv[0][1], kv[0][0]))
                     if level.logic[y][x] == "T"],
        "logic": logic_rows(level),
        "colliders": [{"x": x, "y": y, "w": w, "h": h} for x, y, w, h in wall_rectangles(level)],
        "props": props,
        "lights": level.lights,
    }
    if level.arena:
        x0, y0, x1, y1 = level.arena
        data["arena"] = {"x": x0, "y": y0, "w": x1 - x0, "h": y1 - y0}
    with open(os.path.join(OUT_DIR, "act%d.json" % number), "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
    flat = compose_preview(level, back, front, props, lit=False)
    lit = compose_preview(level, back, front, props, lit=True)
    Image.fromarray(flat, "RGBA").save(os.path.join(PREVIEW_DIR, "act%d_preview.png" % number))
    Image.fromarray(lit, "RGBA").save(os.path.join(PREVIEW_DIR, "act%d_lit.png" % number))
    print("act%d %s: %dx%d cells, %d props, %d lights, %d colliders" % (
        number, level.name, level.w, level.h, len(props), len(level.lights), len(data["colliders"])))
    for y in range(level.h):
        for x in range(level.w):
            if level.logic[y][x] in ("N", "T") and (x, y) not in level.ids:
                problems.append("%s at (%d,%d) has no text id" % (level.logic[y][x], x, y))
    for p in problems:
        print("  WARNING:", p)
    return problems


if __name__ == "__main__":
    import levels_vesper  # noqa: E402  (level layouts live in their own file)
    export_rf_props()
    for n, build in ((1, levels_vesper.act1), (2, levels_vesper.act2), (3, levels_vesper.act3)):
        write_level(build(Level), n)
