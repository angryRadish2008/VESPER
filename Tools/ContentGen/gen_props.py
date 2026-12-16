#!/usr/bin/env python3
"""Church / cult props for VESPER as pixel art (RF-Castle style: 16 px = 1 unit, 3/4 view, light from top-left).
Run:  python3 Tools/ContentGen/gen_props.py
Output: Assets/Art/Generated/Props/<name>.png  (RGBA, alpha 0/255 only, drawn standing on the bottom row)."""
import math, os, random
from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Art", "Generated", "Props")

# ---------------------------------------------------------------- palette (sampled from RF Castle)
OL = "#14110f"                                   # outline
ST = ["#1a1512", "#2a221f", "#362e2b", "#454135", "#574e49"]      # stone dark -> light
WD = ["#1f1611", "#2e2219", "#43322a", "#5a4535", "#77614a"]      # wood dark -> light
IR = ["#1a1817", "#2c2a29", "#43403d", "#5e5a55", "#8a857a"]      # iron
RD = ["#2d1d1d", "#442929", "#5a2a26", "#7a3a34", "#96504a"]      # cloth / paint red
GD = ["#4a3c22", "#6f5a2e", "#9a8040", "#c4a95a"]                 # gold-ish trim
CL = ["#4b3f31", "#6b5c47", "#8a7a60", "#a89878"]                 # cloth / sack
BN = ["#3e392f", "#6a6454", "#9a927c", "#c0b8a0"]                 # bone
WX = ["#8a8068", "#b4aa90", "#d8d0b4"]                            # wax
BL = ["#2a0a0a", "#4a1212", "#651a1a", "#822424"]                 # blood
FL = ["#c8501a", "#ff8a24", "#ffc23a", "#fff0a0"]                 # flame
DK = "#0b0908"                                                    # dark passage
PAPER = ["#8a8068", "#b4aa90", "#d4ccb0"]


# ---------------------------------------------------------------- helpers
def new(w, h):
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)

def rect(d, x0, y0, x1, y1, c):
    d.rectangle([x0, y0, x1, y1], fill=c)

def px(d, pts, c):
    for p in pts:
        d.point(p, fill=c)

def obox(d, x0, y0, x1, y1, fill, ol=OL):
    """Rectangle with a 1 px outline."""
    d.rectangle([x0, y0, x1, y1], fill=ol)
    if x1 - x0 > 1 and y1 - y0 > 1:
        d.rectangle([x0 + 1, y0 + 1, x1 - 1, y1 - 1], fill=fill)

def poly(d, pts, fill, ol=OL):
    d.polygon(pts, fill=fill, outline=ol)

def mix(a, b, t):
    pa = tuple(int(a[i:i + 2], 16) for i in (1, 3, 5))
    pb = tuple(int(b[i:i + 2], 16) for i in (1, 3, 5))
    return "#%02x%02x%02x" % tuple(round(pa[i] + (pb[i] - pa[i]) * t) for i in range(3))

def grain(d, x0, y0, x1, y1, col, seed, n, vertical=False):
    """Short wood-grain dashes."""
    r = random.Random(seed)
    for _ in range(n):
        x, y = r.randint(x0, x1), r.randint(y0, y1)
        ln = r.randint(2, 4)
        for i in range(ln):
            q = (x, y + i) if vertical else (x + i, y)
            if x0 <= q[0] <= x1 and y0 <= q[1] <= y1:
                d.point(q, fill=col)

def planks(d, x0, y0, x1, y1, step, vertical, base, line, light):
    """Fill with plank lines (dark seam + light edge next to it)."""
    rect(d, x0, y0, x1, y1, base)
    if vertical:
        for x in range(x0 + step, x1 + 1, step):
            d.line([(x, y0), (x, y1)], fill=line)
            if x + 1 <= x1:
                d.line([(x + 1, y0), (x + 1, y1)], fill=light)
    else:
        for y in range(y0 + step, y1 + 1, step):
            d.line([(x0, y), (x1, y)], fill=line)
            if y + 1 <= y1:
                d.line([(x0, y + 1), (x1, y + 1)], fill=light)

def auto_outline(im, col=OL, bottom=True):
    """Turn the outermost opaque pixels (4-neighbourhood against transparent / canvas edge) into outline."""
    w, h = im.size
    src = im.load()
    edge = []
    for y in range(h):
        for x in range(w):
            if src[x, y][3] == 0:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                out = not (0 <= nx < w and 0 <= ny < h)
                if out and dy == 1 and not bottom:
                    continue
                if out or src[nx, ny][3] == 0:
                    edge.append((x, y))
                    break
    for p in edge:
        src[p] = ImageDraw.ImageColor.getcolor(col, "RGBA")
    return set(edge)

def stone_noise(d, x0, y0, x1, y1, seed, n, cols, mask=None):
    r = random.Random(seed)
    for _ in range(n):
        x, y = r.randint(x0, x1), r.randint(y0, y1)
        if mask is None or mask(x, y):
            d.point((x, y), fill=r.choice(cols))

def blocks(d, x0, y0, x1, y1, bw, bh, base, line, light, seed, off=True):
    """Brick/stone-block pattern with top-left highlights."""
    rect(d, x0, y0, x1, y1, base)
    r = random.Random(seed)
    row = 0
    for y in range(y0, y1 + 1, bh):
        shift = (bw // 2 if row % 2 and off else 0)
        d.line([(x0, y), (x1, y)], fill=line)
        if y + 1 <= y1:
            d.line([(x0, y + 1), (x1, y + 1)], fill=light)
        for x in range(x0 - shift, x1 + 1, bw):
            if x0 <= x <= x1:
                d.line([(x, y), (x, min(y + bh - 1, y1))], fill=line)
            if x0 <= x + 1 <= x1 and y + 2 <= y1:
                d.point((x + 1, y + 2), fill=light)
        row += 1
    stone_noise(d, x0, y0, x1, y1, seed + 1, (x1 - x0) * (y1 - y0) // 14, [line, base, light])

def save(im, name):
    os.makedirs(OUT, exist_ok=True)
    a = im.load()
    for y in range(im.height):                       # alpha strictly 0/255
        for x in range(im.width):
            if a[x, y][3] not in (0, 255):
                a[x, y] = (0, 0, 0, 0) if a[x, y][3] < 128 else a[x, y][:3] + (255,)
    im.save(os.path.join(OUT, name + ".png"))


# ---------------------------------------------------------------- crates, sacks
def crate(im, d, x, y, w, h, top, seed):
    """Wooden crate, top face `top` rows, front below; (x, y) = top-left, outline included."""
    obox(d, x, y, x + w - 1, y + h - 1, WD[2])
    rect(d, x + 1, y + 1, x + w - 2, y + top - 1, WD[3])                # top face
    d.line([(x + 1, y + 1), (x + w - 2, y + 1)], fill=WD[4])
    d.line([(x + 1, y + top), (x + w - 2, y + top)], fill=WD[0])        # edge between top/front
    planks(d, x + 1, y + 2, x + w - 2, y + top - 1, 2, False, WD[3], WD[2], WD[3])
    fy0, fy1 = y + top + 1, y + h - 2
    rect(d, x + 1, fy0, x + w - 2, fy1, WD[2])
    for yy in range(fy0 + 2, fy1, 3):                                    # front slats
        d.line([(x + 1, yy), (x + w - 2, yy)], fill=WD[1])
    rect(d, x + 1, fy0, x + 2, fy1, WD[1])                               # corner posts
    rect(d, x + w - 3, fy0, x + w - 2, fy1, WD[1])
    d.line([(x + 3, fy1 - 1), (x + w - 4, fy0 + 1)], fill=WD[1])         # brace
    d.line([(x + 3, fy1), (x + w - 4, fy0 + 2)], fill=WD[3])
    d.line([(x + 1, fy0), (x + 1, fy1)], fill=WD[3])                     # left highlight
    grain(d, x + 3, fy0, x + w - 4, fy1, WD[1], seed, 3)

def make_crate():
    im, d = new(16, 16)
    crate(im, d, 0, 0, 16, 16, 6, 1)
    return im

def make_crate_stack():
    im, d = new(16, 32)
    crate(im, d, 0, 16, 16, 16, 6, 2)
    crate(im, d, 2, 3, 14, 15, 5, 3)
    return im

def make_crates_wide():
    im, d = new(32, 24)
    crate(im, d, 16, 10, 16, 14, 5, 4)
    crate(im, d, 0, 8, 16, 16, 6, 5)
    crate(im, d, 3, 0, 11, 11, 4, 6)
    return im

def make_sack():
    im, d = new(16, 16)
    c = CL
    d.ellipse([1, 4, 14, 15], fill=c[1])
    rect(d, 5, 2, 10, 6, c[1])
    d.polygon([(4, 0), (6, 3), (9, 3), (11, 0), (12, 3), (10, 5), (5, 5), (3, 3)], fill=c[1])
    d.ellipse([1, 6, 9, 14], fill=c[2])                                   # lit side
    d.ellipse([3, 7, 9, 12], fill=c[2])
    d.arc([2, 5, 14, 16], 300, 90, fill=c[0])
    px(d, [(10, 9), (11, 10), (12, 11), (11, 12), (10, 13), (12, 8)], c[0])
    d.line([(5, 6), (10, 6)], fill=GD[0])                                 # tie
    px(d, [(5, 6), (6, 6)], c[0])
    px(d, [(4, 8), (5, 9), (4, 10)], c[3])
    px(d, [(3, 10), (4, 11)], c[3])
    auto_outline(im)
    return im


# ---------------------------------------------------------------- pews
def pew_base(d, broken):
    W = WD
    # backrest: top face + front board
    seatrow = 12
    obox(d, 1, 0, 46, 11, W[2])
    rect(d, 2, 1, 45, 3, W[3])
    d.line([(2, 1), (45, 1)], fill=W[4])
    d.line([(2, 4), (45, 4)], fill=W[0])
    rect(d, 2, 5, 45, 9, W[2])
    d.line([(2, 7), (45, 7)], fill=W[1])
    d.line([(2, 5), (45, 5)], fill=W[3])
    grain(d, 3, 5, 44, 9, W[1], 11, 7)
    # seat
    obox(d, 0, seatrow, 47, 19, W[3])
    rect(d, 1, seatrow + 1, 46, seatrow + 3, W[4])
    d.line([(1, seatrow + 1), (46, seatrow + 1)], fill=mix(W[4], "#a08a6a", 0.5))
    rect(d, 1, seatrow + 4, 46, 18, W[2])
    d.line([(1, seatrow + 4), (46, seatrow + 4)], fill=W[1])
    grain(d, 2, seatrow + 1, 45, seatrow + 3, W[3], 12, 6)

def pew_legs(d, xs):
    for x in xs:
        obox(d, x, 20, x + 3, 23, WD[2])
        d.line([(x + 1, 20), (x + 1, 22)], fill=WD[3])

def make_pew():
    im, d = new(48, 24)
    pew_base(d, False)
    pew_legs(d, [3, 41])
    rect(d, 7, 20, 40, 21, WD[0])                                          # apron shadow
    return im

def make_pew_broken():
    im, d = new(48, 24)
    # left half intact
    obox(d, 1, 0, 27, 11, WD[2])
    rect(d, 2, 1, 26, 3, WD[3]); d.line([(2, 1), (26, 1)], fill=WD[4])
    d.line([(2, 4), (26, 4)], fill=WD[0]); rect(d, 2, 5, 26, 9, WD[2])
    d.line([(2, 7), (26, 7)], fill=WD[1]); grain(d, 3, 5, 25, 9, WD[1], 21, 4)
    obox(d, 0, 12, 27, 19, WD[3])
    rect(d, 1, 13, 26, 15, WD[4]); rect(d, 1, 16, 26, 18, WD[2])
    d.line([(1, 16), (26, 16)], fill=WD[1])
    pew_legs(d, [3])
    rect(d, 7, 20, 24, 21, WD[0])
    # right end collapsed: seat slumps down to the floor
    poly(d, [(27, 11), (36, 15), (46, 20), (47, 23), (38, 22), (27, 19)], WD[3])
    d.line([(28, 12), (36, 16)], fill=WD[4]); d.line([(37, 17), (45, 21)], fill=WD[4])
    d.line([(28, 18), (38, 21)], fill=WD[1])
    px(d, [(33, 15), (34, 16), (40, 19)], WD[0])                           # crack
    # broken backrest board hanging askew
    poly(d, [(26, 3), (34, 5), (42, 11), (41, 14), (33, 10), (26, 8)], WD[2])
    d.line([(27, 4), (34, 6)], fill=WD[3]); d.line([(34, 7), (41, 12)], fill=WD[1])
    px(d, [(26, 5), (26, 6), (27, 7), (28, 5)], OL)                        # jagged break
    # loose plank on the floor + splinters
    poly(d, [(29, 20), (36, 19), (37, 21), (30, 23)], WD[3])
    d.line([(30, 21), (36, 20)], fill=WD[4])
    px(d, [(43, 23), (44, 22), (41, 23)], WD[2])
    px(d, [(46, 18), (45, 17)], WD[1])
    return im


# ---------------------------------------------------------------- crosses
def cross_shape(d, x0, y0, x1, y1, ay0, ay1, ax0, ax1, base, hi, lo):
    """Cross: vertical beam x0..x1 / y0..y1, crossbar rows ay0..ay1 spanning ax0..ax1."""
    d.rectangle([x0, y0, x1, y1], fill=OL)
    d.rectangle([ax0, ay0, ax1, ay1], fill=OL)
    d.rectangle([x0 + 1, y0 + 1, x1 - 1, y1 - 1], fill=base)
    d.rectangle([ax0 + 1, ay0 + 1, ax1 - 1, ay1 - 1], fill=base)
    d.rectangle([x0 + 1, ay0 + 1, x1 - 1, ay1 - 1], fill=base)
    d.line([(x0 + 1, y0 + 1), (x0 + 1, y1 - 1)], fill=hi)
    d.line([(ax0 + 1, ay0 + 1), (ax1 - 1, ay0 + 1)], fill=hi)
    d.line([(x1 - 1, ay1), (x1 - 1, y1 - 1)], fill=lo)
    d.line([(ax0 + 1, ay1 - 1), (ax1 - 1, ay1 - 1)], fill=lo)

def make_cross_stand():
    im, d = new(16, 32)
    cross_shape(d, 6, 0, 9, 25, 5, 9, 1, 14, WD[2], WD[3], WD[1])
    grain(d, 7, 10, 8, 24, WD[1], 31, 3, True)
    # stone base: small step + plinth
    obox(d, 4, 24, 11, 27, ST[3]); rect(d, 5, 25, 10, 25, ST[4])
    obox(d, 1, 27, 14, 31, ST[2]); rect(d, 2, 28, 13, 28, ST[3])
    d.line([(2, 28), (13, 28)], fill=ST[4]); d.line([(2, 29), (13, 29)], fill=ST[3])
    d.line([(2, 30), (13, 30)], fill=ST[1]); px(d, [(6, 29), (7, 30), (10, 29)], ST[1])
    return im

def make_cross_wall():
    im, d = new(16, 24)
    cross_shape(d, 6, 0, 9, 23, 5, 9, 1, 14, WD[2], WD[3], WD[1])
    grain(d, 7, 10, 8, 22, WD[1], 32, 3, True)
    px(d, [(7, 3), (8, 3)], IR[3])                                          # nail heads
    return im

def make_cross_inverted_wall():
    im, d = new(16, 24)
    obox(d, 2, 0, 13, 23, WD[1])                                            # wooden board
    rect(d, 3, 1, 12, 22, WD[2])
    d.line([(3, 1), (3, 22)], fill=WD[3])
    for x in (6, 9):
        d.line([(x, 1), (x, 22)], fill=WD[1])
    grain(d, 3, 1, 12, 22, WD[1], 41, 4, True)
    r, rl = RD[2], RD[1]
    d.ellipse([5, 2, 10, 7], outline=r)                                     # circle
    px(d, [(5, 4), (5, 5)], RD[3])
    d.rectangle([7, 8, 8, 21], fill=r)                                      # long stem down
    d.rectangle([4, 15, 11, 16], fill=r)                                    # crossbar low
    d.line([(8, 8), (8, 21)], fill=rl)
    d.line([(4, 16), (11, 16)], fill=rl)
    px(d, [(7, 8), (7, 21), (4, 15)], RD[3])
    px(d, [(8, 22), (7, 22)], rl)                                           # paint drips
    px(d, [(11, 17), (11, 18), (5, 17)], rl)
    return im


# ---------------------------------------------------------------- coffins
def coffin_outline():
    return [(4, 0), (11, 0), (14, 6), (11, 27), (4, 27), (1, 6)]

def make_coffin():
    im, d = new(16, 32)
    poly(d, coffin_outline(), WD[3])
    d.polygon([(5, 1), (10, 1), (13, 6), (10, 26), (5, 26), (2, 6)], fill=WD[2])
    d.line([(5, 1), (2, 6)], fill=WD[4]); d.line([(5, 1), (10, 1)], fill=WD[4])
    d.line([(3, 7), (3, 14)], fill=WD[3])
    d.line([(6, 3), (6, 25)], fill=WD[1]); d.line([(9, 3), (9, 25)], fill=WD[1])   # board seams
    d.line([(7, 4), (7, 24)], fill=WD[3])
    d.rectangle([6, 7, 9, 8], fill=GD[1]); d.rectangle([7, 5, 8, 14], fill=GD[1])  # brass cross
    px(d, [(7, 6), (7, 9)], GD[2])
    px(d, [(2, 12), (13, 12), (3, 20), (12, 20)], GD[0])                      # handles
    # foot end (front face)
    obox(d, 4, 27, 11, 31, WD[1])
    rect(d, 5, 28, 10, 30, WD[2]); d.line([(5, 28), (10, 28)], fill=WD[3])
    d.line([(5, 30), (10, 30)], fill=WD[0])
    return im

def make_coffin_open():
    im, d = new(16, 32)
    body = [(3, 0), (8, 0), (11, 6), (9, 27), (3, 27), (0, 6)]
    poly(d, body, WD[3])
    d.polygon([(4, 2), (7, 2), (9, 6), (8, 25), (4, 25), (2, 6)], fill="#100c0a")       # dark inside
    d.line([(4, 2), (7, 2)], fill=WD[0]); d.line([(2, 6), (4, 2)], fill=WD[0])
    d.polygon([(4, 3), (7, 3), (8, 6), (7, 8), (4, 8), (3, 6)], fill=RD[0])              # faded pillow
    d.line([(5, 15), (7, 14)], fill="#1c1410"); d.line([(5, 20), (7, 21)], fill="#1c1410")
    d.line([(3, 0), (8, 0)], fill=WD[4]); d.line([(0, 6), (3, 0)], fill=WD[4])
    obox(d, 3, 27, 9, 31, WD[1]); rect(d, 4, 28, 8, 30, WD[2]); d.line([(4, 28), (8, 28)], fill=WD[3])
    # lid leaning on the right side
    lid = [(11, 4), (13, 2), (15, 5), (15, 29), (13, 31), (11, 28)]
    poly(d, lid, WD[2])
    d.line([(12, 6), (12, 27)], fill=WD[3]); d.line([(14, 6), (14, 28)], fill=WD[1])
    px(d, [(13, 4), (13, 12), (13, 19)], GD[1])
    return im


# ---------------------------------------------------------------- lectern, bookshelf, table
def make_lectern():
    im, d = new(16, 24)
    obox(d, 3, 21, 12, 23, ST[2]); d.line([(4, 22), (11, 22)], fill=ST[3])   # base
    obox(d, 6, 11, 9, 21, WD[2]); d.line([(7, 12), (7, 20)], fill=WD[3])    # column
    poly(d, [(3, 1), (12, 1), (15, 10), (0, 10)], WD[3])                    # slanted desk
    d.line([(4, 2), (11, 2)], fill=WD[4]); d.line([(1, 9), (14, 9)], fill=WD[1])
    obox(d, 1, 10, 14, 12, WD[2])                                           # front lip
    d.line([(2, 11), (13, 11)], fill=WD[3])
    # open book
    poly(d, [(4, 3), (11, 3), (13, 8), (2, 8)], PAPER[1], ol="#2a221f")
    d.line([(7, 3), (7, 8)], fill=WD[1]); d.line([(8, 3), (8, 8)], fill=PAPER[0])
    for y in (4, 6):
        d.line([(4 if y == 4 else 3, y), (6, y)], fill=PAPER[0])
        d.line([(9, y), (11 if y == 4 else 12, y)], fill=PAPER[0])
    px(d, [(5, 5), (10, 5), (4, 7), (11, 7)], PAPER[2])
    return im

BOOK_COLS = ["#5a2a26", "#2f4a45", "#4a3a2a", "#3a3a52", "#6b5c47", "#503040", "#3e4a2e"]

def books(d, x0, x1, ybase, hmax, seed, gaps=()):
    r = random.Random(seed)
    x = x0
    while x < x1 - 1:
        if any(g0 <= x <= g1 for g0, g1 in gaps):
            x += 1
            continue
        w = r.choice([2, 2, 3, 3, 4])
        h = r.randint(hmax - 3, hmax)
        c = r.choice(BOOK_COLS)
        if x + w > x1:
            break
        d.rectangle([x, ybase - h + 1, x + w - 1, ybase], fill=c)
        d.line([(x, ybase - h + 1), (x, ybase)], fill=mix(c, "#a89878", 0.28))
        d.line([(x + w - 1, ybase - h + 1), (x + w - 1, ybase)], fill=mix(c, "#000000", 0.45))
        d.point((x + 1 if w > 2 else x, ybase - h + 3), fill=GD[1])
        x += w

def make_bookshelf():
    im, d = new(32, 32)
    obox(d, 0, 0, 31, 31, WD[2])
    rect(d, 1, 1, 30, 3, WD[3]); d.line([(1, 1), (30, 1)], fill=WD[4])      # cornice top face
    d.line([(1, 4), (30, 4)], fill=WD[0])
    rect(d, 3, 5, 28, 29, "#150f0c")                                        # dark back
    rect(d, 1, 5, 2, 30, WD[2]); rect(d, 29, 5, 30, 30, WD[1])
    d.line([(1, 5), (1, 30)], fill=WD[3])
    for y in (14, 23):                                                       # shelf boards
        rect(d, 1, y, 30, y + 1, WD[2]); d.line([(1, y), (30, y)], fill=WD[4])
        d.line([(3, y + 2), (28, y + 2)], fill="#0c0807")
    rect(d, 1, 29, 30, 30, WD[2]); d.line([(1, 29), (30, 29)], fill=WD[3])
    books(d, 3, 29, 13, 8, 51)
    books(d, 3, 29, 22, 8, 52, gaps=[(18, 24)])
    # leaning book + one fallen across the gap on shelf 2
    poly(d, [(18, 22), (20, 22), (25, 15), (23, 15)], "#3a3a52", ol="#1c1c28")
    d.rectangle([25, 20, 28, 22], fill="#5a2a26")
    # bottom shelf: fallen books lying flat + a tilted one
    books(d, 3, 14, 28, 7, 53)
    rect(d, 15, 26, 22, 28, "#4a3a2a"); d.line([(15, 26), (22, 26)], fill="#7a6a52")
    rect(d, 17, 23 + 2, 26, 25, "#503040"); d.line([(17, 25), (26, 25)], fill="#80505a")
    d.line([(15, 28), (22, 28)], fill="#241a12")
    poly(d, [(24, 28), (26, 28), (28, 22), (26, 22)], "#2f4a45", ol="#16231f")
    px(d, [(5, 6), (11, 6), (22, 7), (27, 6)], "#2a221f")                  # cobwebs / dust
    return im

def make_table():
    im, d = new(32, 24)
    for x in (1, 27):                                                        # legs
        obox(d, x, 16, x + 3, 23, WD[2]); d.line([(x + 1, 17), (x + 1, 22)], fill=WD[3])
    obox(d, 0, 1, 31, 17, WD[3])
    rect(d, 1, 2, 30, 12, WD[4]); d.line([(1, 2), (30, 2)], fill="#8a7458")
    planks(d, 1, 2, 30, 12, 4, False, WD[4], WD[3], WD[4])
    rect(d, 1, 13, 30, 16, WD[2]); d.line([(1, 13), (30, 13)], fill=WD[1])
    d.line([(1, 14), (30, 14)], fill=WD[3])
    grain(d, 2, 3, 29, 12, WD[3], 61, 8)
    # papers
    poly(d, [(4, 5), (11, 4), (12, 9), (5, 10)], PAPER[2], ol="#4a4234")
    d.line([(6, 6), (10, 5)], fill=PAPER[0]); d.line([(6, 8), (10, 7)], fill=PAPER[0])
    poly(d, [(13, 7), (19, 7), (19, 11), (13, 11)], PAPER[1], ol="#4a4234")
    d.line([(14, 8), (18, 8)], fill=PAPER[0]); d.line([(14, 10), (17, 10)], fill=PAPER[0])
    # candle stub with a wax puddle
    d.ellipse([22, 8, 27, 11], fill=WX[0])
    rect(d, 23, 5, 25, 9, WX[1]); d.line([(23, 5), (23, 9)], fill=WX[2])
    px(d, [(26, 9), (27, 10)], WX[0])
    px(d, [(24, 4)], "#2a221f"); px(d, [(24, 3)], FL[3]); px(d, [(24, 2)], FL[2])
    return im


# ---------------------------------------------------------------- cage, chains
def make_cage():
    im, d = new(16, 32)
    rect(d, 1, 3, 14, 27, OL)
    rect(d, 2, 4, 13, 27, "#0f0c0b")                                         # dark interior
    # top cap with ring
    poly(d, [(3, 0), (12, 0), (14, 3), (1, 3)], "#5a3a28")
    d.line([(4, 1), (11, 1)], fill="#8a5a3a"); d.line([(2, 2), (13, 2)], fill="#6f4630")
    px(d, [(7, 0), (8, 0)], OL)
    for x in (3, 6, 9, 12):                                                  # bars
        d.line([(x, 4), (x, 27)], fill="#4a3326")
        d.line([(x - 1 if x == 3 else x, 4), (x - 1 if x == 3 else x, 27)], fill="#4a3326")
    d.line([(2, 4), (2, 27)], fill="#6f4630"); d.line([(5, 4), (5, 27)], fill="#6f4630")
    d.line([(8, 4), (8, 27)], fill="#6f4630"); d.line([(11, 4), (11, 27)], fill="#5a3a28")
    d.line([(13, 4), (13, 27)], fill="#3a281e")
    for y in (4, 15):                                                        # bands
        rect(d, 1, y, 14, y + 1, "#4a3326"); d.line([(1, y), (14, y)], fill="#7c5a3a")
    px(d, [(3, 15), (9, 5), (12, 17), (6, 16)], "#a0623a")                   # rust spots
    obox(d, 0, 27, 15, 31, "#4a3326")
    rect(d, 1, 28, 14, 28, "#7c5a3a"); rect(d, 1, 30, 14, 30, "#2a1c14")
    px(d, [(5, 29), (10, 29), (13, 28)], "#a0623a")
    return im

def chain(d, x, y0, y1):
    i = 0
    for y in range(y0, y1, 3):
        if i % 2 == 0:
            d.rectangle([x - 1, y, x + 1, y + 3], outline=IR[2])
            d.point((x, y + 1), fill=OL); d.point((x, y + 2), fill=OL)
            d.point((x - 1, y), fill=IR[4])
        else:
            d.line([(x, y), (x, y + 3)], fill=IR[3])
            d.point((x, y + 1), fill=IR[4])
        i += 1

def make_chains_wall():
    im, d = new(16, 32)
    obox(d, 4, 0, 11, 3, IR[2]); d.line([(5, 1), (10, 1)], fill=IR[4])       # wall plate
    px(d, [(5, 2), (10, 2)], IR[0])
    chain(d, 8, 4, 19)
    chain(d, 13, 1, 12)                                                      # loose short chain
    d.rectangle([12, 12, 14, 14], outline=IR[3]); px(d, [(13, 13)], OL)
    # open shackle ring
    d.ellipse([2, 19, 13, 30], outline=IR[0], width=2)
    d.arc([2, 19, 13, 30], 120, 390, fill=IR[3], width=2)
    d.rectangle([6, 17, 10, 21], fill=IR[2], outline=OL)                     # hinge block
    px(d, [(7, 18), (8, 18)], IR[4])
    px(d, [(9, 20), (6, 20)], IR[1])
    rect(d, 6, 31, 9, 31, IR[0])
    return im


# ---------------------------------------------------------------- floor decals
def make_bones():
    im, d = new(16, 16)
    b = BN
    sh = "#1a1512"
    def bone(x0, y0, x1, y1):
        for dy in (1,):                                                       # drop shadow
            d.line([(x0, y0 + dy), (x1, y1 + dy)], fill=sh, width=2)
        d.line([(x0, y0), (x1, y1)], fill=b[2], width=2)
        d.line([(x0, y0 - 1), (x1, y1 - 1)], fill=b[3])
        for (x, y) in ((x0, y0), (x1, y1)):                                   # knobs
            d.rectangle([x - 1, y - 1, x + 1, y + 1], fill=b[3])
            d.point((x + 1, y + 1), fill=b[1])
    bone(4, 3, 12, 4)
    bone(7, 8, 14, 10)
    bone(3, 13, 9, 12)
    # skull fragment
    d.ellipse([0, 6, 4, 10], fill=b[3], outline=b[1])
    px(d, [(1, 8), (2, 8)], sh)
    for p in [(1, 2), (14, 14), (13, 6), (6, 6)]:
        d.point(p, fill=b[1])
    return im

def make_skull():
    im, d = new(16, 16)
    b = BN
    d.ellipse([2, 4, 13, 13], fill=b[2])
    rect(d, 4, 11, 11, 15, b[2])                                             # jaw
    d.ellipse([3, 4, 8, 9], fill=b[3])                                       # lit top-left
    rect(d, 4, 8, 6, 10, b[3])
    rect(d, 4, 7, 6, 9, "#1a1512"); rect(d, 9, 7, 11, 9, "#1a1512")         # eye sockets
    px(d, [(7, 10), (8, 10), (8, 11)], "#1a1512")                            # nose
    for x in (5, 7, 9):                                                      # teeth
        d.line([(x, 13), (x, 14)], fill=b[0])
    d.line([(4, 12), (11, 12)], fill=b[1])
    d.line([(11, 5), (12, 10)], fill=b[1]); px(d, [(10, 12), (11, 13)], b[1])
    # candle wax stub on the crown, dripping over the forehead
    rect(d, 6, 1, 9, 4, WX[1]); rect(d, 6, 1, 6, 4, WX[2])
    px(d, [(7, 0), (8, 0)], WX[1])
    px(d, [(5, 4), (5, 5), (4, 5), (10, 4), (10, 5), (10, 6)], WX[2])
    px(d, [(6, 5), (6, 6), (9, 5)], WX[1])
    px(d, [(7, 4), (8, 4)], WX[0])
    auto_outline(im)
    return im

def make_blood_stain():
    im, d = new(32, 16)
    blobs = [(15, 8, 10, 5), (8, 7, 6, 4), (21, 9, 7, 4), (12, 11, 6, 3), (24, 6, 4, 3), (5, 10, 3, 2)]
    for cx, cy, rx, ry in blobs:
        d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=BL[1])
    for cx, cy, rx, ry in blobs[:4]:
        d.ellipse([cx - rx + 2, cy - ry + 1, cx + rx - 2, cy + ry - 1], fill=BL[2])
    d.ellipse([10, 6, 20, 10], fill=BL[0])                                    # dried, dark centre
    r = random.Random(77)
    for _ in range(26):                                                       # cracks / flecks
        x, y = r.randint(6, 26), r.randint(4, 12)
        if im.getpixel((x, y))[3]:
            d.point((x, y), fill=r.choice([BL[0], BL[3]]))
    for p in [(2, 4), (28, 3), (29, 12), (3, 14), (1, 7), (30, 8), (18, 1), (14, 14)]:  # droplets
        d.point(p, fill=BL[1])
    return im

def circle_pts(cx, cy, r, n=360):
    return [(round(cx + r * math.cos(2 * math.pi * i / n)), round(cy + r * math.sin(2 * math.pi * i / n))) for i in range(n)]

def make_ritual_circle():
    im, d = new(48, 48)
    c = 23.5
    col, dim = "#6a1c1c", "#4a1414"
    r = random.Random(33)
    def put(p, cc):
        if r.random() > 0.07:                                                 # worn gaps in the paint
            d.point(p, fill=cc)
    for rad in (22, 18):
        for p in circle_pts(c, c, rad):
            put(p, col)
    for p in circle_pts(c, c, 3.5):
        put(p, col)
    # pentagram, point down (inverted)
    pts = [(c + 18 * math.sin(2 * math.pi * k / 5), c + 18 * math.cos(2 * math.pi * k / 5)) for k in range(5)]
    for k in range(5):
        a, b = pts[k], pts[(k + 2) % 5]
        n = 60
        for i in range(n + 1):
            put((round(a[0] + (b[0] - a[0]) * i / n), round(a[1] + (b[1] - a[1]) * i / n)), dim)
    # glyphs in the outer ring
    for k in range(10):
        a = 2 * math.pi * k / 10 + 0.3
        gx, gy = round(c + 20 * math.cos(a)), round(c + 20 * math.sin(a))
        kind = k % 3
        if kind == 0:
            px(d, [(gx, gy - 1), (gx, gy), (gx, gy + 1), (gx - 1, gy), (gx + 1, gy)], col)
        elif kind == 1:
            px(d, [(gx - 1, gy + 1), (gx, gy), (gx + 1, gy + 1), (gx - 1, gy - 1), (gx + 1, gy - 1)], col)
        else:
            px(d, [(gx - 1, gy), (gx, gy - 1), (gx + 1, gy), (gx, gy + 1)], col)
    # inverted cross in the centre
    px(d, [(23, 21), (23, 22), (24, 21), (24, 22)], "#822424")
    return im

def make_trapdoor():
    im, d = new(16, 16)
    obox(d, 0, 0, 15, 15, WD[1])
    rect(d, 1, 1, 14, 14, WD[1])
    d.line([(1, 1), (14, 1)], fill=WD[2]); d.line([(1, 1), (1, 14)], fill=WD[2])
    planks(d, 2, 2, 13, 13, 3, True, WD[3], WD[1], WD[4])
    d.rectangle([2, 2, 13, 13], outline=WD[0])
    d.line([(3, 3), (3, 12)], fill=WD[3])
    for x in (4, 11):                                                        # hinges
        rect(d, x, 3, x + 1, 4, IR[2]); d.point((x, 3), fill=IR[4])
    obox(d, 6, 9, 9, 12, IR[2])                                              # ring pull
    px(d, [(7, 10), (8, 10)], DK); px(d, [(6, 9)], IR[4])
    grain(d, 3, 2, 12, 13, WD[2], 91, 4, True)
    return im


# ---------------------------------------------------------------- altar, statue, lights
def flame(d, x, y, big=True):
    """Small flame; (x, y) = bottom-left of a 2-wide flame."""
    px(d, [(x, y), (x + 1, y)], FL[2])
    px(d, [(x, y - 1), (x + 1, y - 1)], FL[3])
    if big:
        px(d, [(x, y - 2)], FL[2]); px(d, [(x + 1, y - 2)], FL[1])
        px(d, [(x, y - 3)], FL[1])

def candle(d, x, ytop, ybase):
    rect(d, x, ytop, x + 1, ybase, WX[1]); d.line([(x, ytop), (x, ybase)], fill=WX[2])
    d.point((x + 1, ybase), fill=WX[0]); d.point((x + 1, ytop + 2), fill=WX[0])
    d.point((x, ytop - 1), fill=OL)
    flame(d, x, ytop - 2)

def make_altar_big():
    im, d = new(64, 40)
    # stone block: top face then front
    obox(d, 0, 12, 63, 39, ST[2])
    blocks(d, 1, 22, 62, 38, 10, 5, ST[2], ST[1], ST[3], 7)
    rect(d, 1, 13, 62, 21, ST[3])
    d.line([(1, 13), (62, 13)], fill=ST[4]); d.line([(1, 13), (1, 21)], fill=ST[4])
    stone_noise(d, 1, 14, 62, 20, 8, 30, [ST[2], ST[4]])
    d.line([(1, 21), (62, 21)], fill=ST[0])
    rect(d, 1, 36, 62, 38, ST[1]); d.line([(1, 36), (62, 36)], fill=ST[2])    # plinth shadow
    # red cloth with gold trim hanging on the front
    rect(d, 9, 22, 54, 35, RD[1])
    for x in range(10, 54, 4):
        d.line([(x, 24), (x, 34)], fill=RD[0])                                # folds
        d.line([(x + 1, 24), (x + 1, 33)], fill=RD[2])
    rect(d, 9, 22, 54, 23, GD[1]); d.line([(9, 22), (54, 22)], fill=GD[3])
    for x in range(9, 55, 3):
        d.point((x, 23), fill=GD[0])
    d.line([(9, 22), (9, 35)], fill=RD[3]); d.line([(54, 22), (54, 35)], fill=RD[0])
    rect(d, 9, 33, 54, 34, GD[1])
    for x in range(10, 54, 2):                                                # fringe
        d.point((x, 35), fill=GD[2] if x % 4 == 0 else GD[0])
    # inverted cross emblem
    rect(d, 31, 26, 32, 33, GD[2]); rect(d, 29, 30, 34, 31, GD[2])
    d.line([(31, 26), (31, 33)], fill=GD[3])
    # candles on the top face
    for cx, yb in ((5, 17), (12, 15), (19, 18), (43, 18), (50, 15), (57, 17)):
        candle(d, cx, yb - 5, yb)
    # open book
    poly(d, [(26, 15), (37, 15), (40, 20), (23, 20)], PAPER[1], ol="#2a221f")
    d.line([(31, 15), (31, 20)], fill=WD[1]); d.line([(32, 15), (32, 20)], fill=PAPER[0])
    for y in (16, 18):
        d.line([(27, y), (30, y)], fill=PAPER[0]); d.line([(33, y), (36, y)], fill=PAPER[0])
    px(d, [(25, 19), (38, 19)], PAPER[2])
    return im

def make_statue_hooded():
    im, d = new(16, 40)
    # pedestal
    obox(d, 1, 30, 14, 39, ST[2])
    rect(d, 2, 31, 13, 32, ST[3]); d.line([(2, 31), (13, 31)], fill=ST[4])
    rect(d, 2, 33, 13, 37, ST[2]); d.line([(2, 33), (13, 33)], fill=ST[1])
    d.line([(2, 34), (2, 38)], fill=ST[3]); d.line([(2, 38), (13, 38)], fill=ST[1])
    stone_noise(d, 2, 34, 13, 38, 71, 8, [ST[1], ST[3]])
    # robed figure
    body = [(6, 1), (9, 1), (11, 3), (12, 8), (11, 12), (13, 16), (14, 29), (1, 29), (2, 16), (4, 12), (3, 8), (4, 3)]
    d.polygon(body, fill="#585349")
    for y in range(1, 30):
        for x in range(0, 16):
            if d.im.getpixel((x, y))[3] if False else False:
                pass
    # shading: lit left, dark right
    sh = Image.new("RGBA", im.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh)
    sd.polygon(body, fill="#585349")
    for y in range(1, 30):
        for x in range(0, 16):
            if sh.getpixel((x, y))[3]:
                if x >= 10:
                    d.point((x, y), fill="#3c3934")
                elif x <= 4:
                    d.point((x, y), fill="#6c675c")
    for y in range(12, 29):                                                   # cloth folds
        d.point((6, y) if y % 5 else (7, y), fill="#3c3934")
        d.point((9, y), fill="#44403a")
    # hood: dark empty face
    d.polygon([(6, 5), (9, 5), (10, 8), (9, 11), (6, 11), (5, 8)], fill="#14110f")
    px(d, [(6, 4), (7, 3)], "#74705f")
    # praying hands
    rect(d, 6, 15, 9, 20, "#8a8576"); rect(d, 7, 14, 8, 14, "#8a8576")
    d.line([(8, 15), (8, 20)], fill="#44403a"); px(d, [(6, 20), (9, 20)], "#3c3934")
    d.line([(1, 29), (14, 29)], fill="#2e2b28")
    auto_outline_region(im, body_only=True)
    return im

def auto_outline_region(im, body_only=True):
    auto_outline(im, bottom=False)

def make_brazier():
    im, d = new(16, 24)
    # flame
    for pts, c in (([(7, 0), (9, 3), (11, 6), (10, 9), (6, 9), (4, 6), (5, 3)], FL[0]),
                   ([(7, 2), (9, 5), (10, 7), (9, 9), (6, 9), (5, 7), (6, 4)], FL[1]),
                   ([(7, 5), (9, 7), (8, 9), (6, 8)], FL[2])):
        d.polygon(pts, fill=c)
    px(d, [(7, 7), (7, 8)], FL[3])
    # tripod legs
    d.line([(3, 14), (1, 23)], fill=IR[2], width=2); d.line([(12, 14), (14, 23)], fill=IR[1], width=2)
    obox(d, 7, 15, 8, 23, IR[2]); d.line([(7, 16), (7, 22)], fill=IR[3])
    rect(d, 0, 23, 2, 23, OL); rect(d, 13, 23, 15, 23, OL)
    d.line([(3, 19), (12, 19)], fill=IR[1]); d.line([(2, 20), (13, 20)], fill=IR[0])  # ring strut
    # bowl
    poly(d, [(1, 9), (14, 9), (13, 12), (11, 15), (4, 15), (2, 12)], IR[2])
    d.line([(2, 10), (13, 10)], fill=IR[1])
    d.line([(2, 12), (4, 14)], fill=IR[3]); d.line([(3, 10), (3, 11)], fill=IR[4])
    d.line([(10, 14), (12, 12)], fill=IR[0])
    # rim with embers
    d.ellipse([1, 8, 14, 11], fill="#2a1410", outline=OL)
    for p in [(4, 9), (6, 10), (8, 9), (10, 10), (12, 9), (5, 9), (9, 10)]:
        d.point(p, fill=FL[0] if p[0] % 2 else FL[1])
    px(d, [(7, 9), (8, 9)], FL[2])
    return im

def make_candle_stand():
    im, d = new(16, 32)
    # foot
    poly(d, [(7, 26), (8, 26), (13, 31), (2, 31)], IR[2])
    d.line([(3, 30), (12, 30)], fill=IR[1]); d.line([(7, 27), (4, 30)], fill=IR[3])
    obox(d, 5, 30, 10, 31, IR[1])
    # stem + knob
    obox(d, 6, 13, 9, 27, IR[2]); d.line([(7, 14), (7, 26)], fill=IR[3])
    obox(d, 5, 18, 10, 21, IR[2]); d.line([(6, 19), (9, 19)], fill=IR[4])
    # arms
    d.line([(2, 12), (13, 12)], fill=OL); d.line([(2, 11), (13, 11)], fill=IR[3])
    d.line([(7, 11), (8, 11)], fill=IR[4])
    for x in (1, 13):
        obox(d, x, 9, x + 2, 12, IR[2])
    obox(d, 6, 8, 9, 11, IR[2])
    # candles
    candle(d, 1, 7, 8) if False else None
    for x, yt, yb in ((2, 5, 8), (7, 2, 7), (12, 5, 8)):
        rect(d, x, yt, x + 1, yb, WX[1]); d.line([(x, yt), (x, yb)], fill=WX[2])
        d.point((x + 1, yt + 1), fill=WX[0])
        flame(d, x, yt - 1, big=False)
        d.point((x, yt - 3), fill=FL[1])
    return im


# ---------------------------------------------------------------- stone frames (gate / door)
def arch_mask(w, h, ox0, ox1, cy, r_in):
    """Opening = inside the arch curve (semicircle radius r_in at centre y=cy) and below it, within x ox0..ox1."""
    m = [[False] * w for _ in range(h)]
    cx = (ox0 + ox1 + 1) / 2.0
    for y in range(h):
        for x in range(ox0, ox1 + 1):
            if y >= cy or (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= r_in ** 2:
                m[y][x] = True
    return m

def frame_stone(w, h, ox0, ox1, cy, r_out, r_in, seed):
    """Stone arch frame (same output for the same arguments); returns (image, opening mask)."""
    im, d = new(w, h)
    cx = w / 2.0
    # silhouette: arch top + straight sides
    sil = [[False] * w for _ in range(h)]
    for y in range(h):
        for x in range(w):
            sil[y][x] = y >= cy or (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= r_out ** 2
    mask = arch_mask(w, h, ox0, ox1, cy, r_in)
    r = random.Random(seed)
    for y in range(h):
        for x in range(w):
            if not sil[y][x] or mask[y][x]:
                continue
            a = math.atan2(y + 0.5 - cy, x + 0.5 - cx)
            dist = math.hypot(x + 0.5 - cx, y + 0.5 - cy)
            if y < cy:                                                        # voussoir ring
                seg = int((a + math.pi) / (math.pi / 9))
                base = ST[2] if seg % 2 else ST[1]
                if abs(((a + math.pi) / (math.pi / 9)) % 1.0) < 0.12 or abs(((a + math.pi) / (math.pi / 9)) % 1.0 - 1) < 0.12:
                    base = ST[0]
                if dist > r_out - 2.2 and a < -math.pi / 2 - 0.02 or (dist > r_out - 2.2 and a < -math.pi / 2 + 0.3 and x < cx):
                    base = ST[3]                                              # lit top-left edge
                if dist < r_in + 1.5:
                    base = ST[0] if base == ST[1] else ST[1]
            else:                                                             # jambs: ashlar courses
                course = (y - int(cy)) // 5
                lt = x < ox0
                base = ST[2] if (course + (0 if lt else 1)) % 2 else ST[1]
                if (y - int(cy)) % 5 == 0:
                    base = ST[3]
                if (y - int(cy)) % 5 == 4:
                    base = ST[0]
                bx = (x * 2 + course * 3) % 7
                if bx == 0:
                    base = ST[0]
                if x == (0 if lt else ox1 + 1) or x == ox0 - 1 or x == ox1 + 1:
                    pass
            if r.random() < 0.08:
                base = r.choice(ST[:4])
            im.putpixel((x, y), tuple(int(base[i:i + 2], 16) for i in (1, 3, 5)) + (255,))
    # base plinth under each jamb
    for x0, x1 in ((0, ox0 - 1), (ox1 + 1, w - 1)):
        for y in range(h - 5, h):
            for x in range(x0, x1 + 1):
                col = ST[3] if y == h - 5 else (ST[2] if y < h - 1 else ST[0])
                im.putpixel((x, y), tuple(int(col[i:i + 2], 16) for i in (1, 3, 5)) + (255,))
    # inner reveal: darker edge hugging the opening
    for y in range(h):
        for x in range(w):
            if im.getpixel((x, y))[3] and not mask[y][x]:
                for dx, dy in ((1, 0), (-1, 0), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < w and 0 <= ny < h and mask[ny][nx]:
                        im.putpixel((x, y), (0x1a, 0x15, 0x12, 255))
                        break
    # lit top-left of the jamb faces
    for y in range(int(cy), h - 5):
        im.putpixel((1, y), (0x57, 0x4e, 0x49, 255))
    auto_outline(im)
    # keystone
    kx = int(cx) - 2
    for y in range(int(cy - r_out) + 1, int(cy - r_in) - 1):
        for x in range(kx, kx + 4):
            im.putpixel((x, y), (0x57, 0x4e, 0x49, 255) if x == kx else (0x45, 0x41, 0x35, 255))
    return im, mask

def fill_mask(im, mask, col):
    c = tuple(int(col[i:i + 2], 16) for i in (1, 3, 5)) + (255,)
    for y, row in enumerate(mask):
        for x, v in enumerate(row):
            if v:
                im.putpixel((x, y), c)

def passage(im, mask, y_sill):
    """Dark passage fill with a faint lit sill at the bottom."""
    fill_mask(im, mask, DK)
    d = ImageDraw.Draw(im)
    for y, row in enumerate(mask):
        xs = [x for x, v in enumerate(row) if v]
        if not xs:
            continue
        if y >= y_sill:
            d.line([(xs[0], y), (xs[-1], y)], fill="#1a1512" if y == y_sill else "#14110f")
        d.point((xs[0], y), fill="#050404")

def portcullis(im, mask, bottom_y, bars):
    """Iron grid clipped to the opening: vertical bars, spikes ending at bottom_y, horizontal rails."""
    d = ImageDraw.Draw(im)
    h = len(mask)
    def inside(x, y):
        return 0 <= y < h and 0 <= x < len(mask[0]) and mask[y][x]
    for x in bars:
        for y in range(0, bottom_y - 3):
            if inside(x, y) and inside(x + 1, y):
                d.point((x, y), fill=IR[3]); d.point((x + 1, y), fill=IR[1])
        # spike tip
        for k, (dx, col) in enumerate(((0, IR[4]), (0, IR[3]), (0, IR[2]))):
            y = bottom_y - 3 + k
            if inside(x, y):
                d.point((x, y), fill=col)
                if k < 2:
                    d.point((x + 1, y), fill=IR[1])
        if inside(x, bottom_y):
            d.point((x, bottom_y), fill=IR[3])
    for y in range(4, bottom_y - 4, 12):                                      # horizontal rails
        for x in range(len(mask[0])):
            if inside(x, y) and inside(x, y + 1):
                d.point((x, y), fill=IR[4] if x % 2 else IR[3]); d.point((x, y + 1), fill=IR[0])
    d.line  # (no-op reference for readability)

def make_gate(closed):
    im, mask = frame_stone(48, 48, 10, 37, 23, 24, 14, 5)
    passage(im, mask, 44)
    bars = [11 + 3 * i for i in range(9)]
    if closed:
        portcullis(im, mask, 45, bars)
    else:
        portcullis(im, mask, 20, bars)                                        # raised: only spikes near the top
        d = ImageDraw.Draw(im)
        for x in (11, 20, 29):                                                # raised-bars hint: faint glints in the dark
            if mask[30][x]:
                d.point((x, 33), fill="#1c1917")
    return im

def make_door(closed):
    im, mask = frame_stone(32, 48, 6, 25, 16, 16, 10, 9)
    passage(im, mask, 45)
    d = ImageDraw.Draw(im)
    def inside(x, y):
        return 0 <= y < len(mask) and 0 <= x < len(mask[0]) and mask[y][x]
    if closed:
        for wing, (x0, x1) in enumerate(((6, 15), (16, 25))):
            for y in range(len(mask)):
                for x in range(x0, x1 + 1):
                    if inside(x, y) and y < 46:
                        c = WD[2] if (x - x0) % 3 else WD[1]
                        if (x - x0) % 3 == 1:
                            c = WD[3]
                        d.point((x, y), fill=c)
            for y in (14, 28, 40):                                            # iron bands
                for x in range(x0, x1 + 1):
                    if inside(x, y):
                        d.point((x, y), fill=IR[3]); d.point((x, y + 1), fill=IR[1]) if inside(x, y + 1) else None
                for x in (x0 + 1, x1 - 1):
                    d.point((x, y), fill=IR[4])
            if wing == 0:                                                     # lit left edge of the left wing
                for y in range(10, 46):
                    if inside(x0, y):
                        d.point((x0, y), fill=WD[3])
        d.line([(15, 8), (15, 45)], fill=OL); d.line([(16, 8), (16, 45)], fill="#0f0c0b")
        for y in range(7, 46):                                                # trim arched top rows to opening
            pass
        px(d, [(13, 24), (14, 24), (13, 25), (18, 24), (17, 24), (18, 25)], IR[4])  # ring handles
        px(d, [(13, 26), (18, 26)], IR[1])
        grain(d, 7, 8, 24, 44, WD[1], 17, 8, True)
    else:
        for x0, x1, lit in ((6, 8, True), (23, 25, False)):                   # wings seen edge-on at the sides
            for y in range(len(mask)):
                for x in range(x0, x1 + 1):
                    if inside(x, y) and y < 46:
                        d.point((x, y), fill=WD[3] if (lit and x == x0) else WD[1] if x == x1 else WD[2])
            for y in (14, 28, 40):
                for x in range(x0, x1 + 1):
                    if inside(x, y):
                        d.point((x, y), fill=IR[3])
            d.line([(x1 + 1 if x0 == 6 else x0 - 1, 9), (x1 + 1 if x0 == 6 else x0 - 1, 45)], fill=OL)
        for y in range(12, 46):                                               # faint light from the dark room
            d.point((16, y), fill="#12100f"); d.point((15, y), fill="#12100f")
    return im


# ---------------------------------------------------------------- stairs
def make_stairs_up():
    im, d = new(32, 32)
    # side walls with top faces
    for x0, x1 in ((0, 3), (28, 31)):
        obox(d, x0, 0, x1, 31, ST[2])
        rect(d, x0 + 1, 1, x1 - 1, 30, ST[2])
    blocks(d, 1, 4, 2, 30, 2, 4, ST[2], ST[1], ST[3], 21)
    blocks(d, 29, 4, 30, 30, 2, 4, ST[1], ST[0], ST[2], 22)
    rect(d, 1, 1, 2, 3, ST[3]); rect(d, 29, 1, 30, 3, ST[2])
    # steps going away: nearest at the bottom, fading into darkness at the top
    y = 31
    k = 0
    while y > 0:
        t = max(0.0, 1 - y / 31.0)                                            # 0 near .. 1 far
        fade = min(1.0, t * 1.15)
        tread = mix("#574e49", "#0b0908", fade ** 0.8)
        riser = mix("#2a221f", "#0b0908", fade ** 0.8)
        edge = mix("#7a706a", "#0b0908", fade)
        for yy in range(y, y - 5, -1):
            if yy < 1:
                break
            col = riser if yy >= y - 1 else tread
            d.line([(4, yy), (27, yy)], fill=col)
        if y - 2 >= 1:
            d.line([(4, y - 2), (27, y - 2)], fill=edge)
        y -= 5
        k += 1
    for yy in range(1, 6):                                                    # solid darkness at the top
        d.line([(4, yy), (27, yy)], fill=DK)
    d.line([(4, 31), (27, 31)], fill=ST[0])
    d.line([(4, 5), (4, 30)], fill=ST[0]); d.line([(27, 5), (27, 30)], fill=ST[0])
    stone_noise(d, 5, 12, 26, 30, 23, 18, ["#2a221f", "#454135"])
    return im


# ---------------------------------------------------------------- main
PROPS = {
    "pew": make_pew, "pew_broken": make_pew_broken,
    "cross_stand": make_cross_stand, "cross_wall": make_cross_wall, "cross_inverted_wall": make_cross_inverted_wall,
    "crate": make_crate, "crate_stack": make_crate_stack, "crates_wide": make_crates_wide, "sack": make_sack,
    "coffin": make_coffin, "coffin_open": make_coffin_open,
    "lectern": make_lectern, "bookshelf": make_bookshelf, "table": make_table,
    "cage": make_cage, "chains_wall": make_chains_wall,
    "bones": make_bones, "skull": make_skull, "blood_stain": make_blood_stain, "ritual_circle": make_ritual_circle,
    "altar_big": make_altar_big, "statue_hooded": make_statue_hooded,
    "brazier": make_brazier, "candle_stand": make_candle_stand,
    "gate_closed": lambda: make_gate(True), "gate_open": lambda: make_gate(False),
    "door_closed": lambda: make_door(True), "door_open": lambda: make_door(False),
    "stairs_up": make_stairs_up, "trapdoor": make_trapdoor,
}

def main():
    for name, fn in PROPS.items():
        save(fn(), name)
    print("props ->", OUT, len(PROPS))

if __name__ == "__main__":
    main()
