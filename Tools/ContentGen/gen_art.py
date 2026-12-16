#!/usr/bin/env python3
"""Procedural pixel art for VESPER (sprites + illustrations). Pillow + numpy, deterministic.
Run from anywhere:  python3 Tools/ContentGen/gen_art.py
Output: Assets/Art/Generated/{Sprites,Illustrations}/*.png  (no AA, Bayer dithering, no text)."""
import math, os, random
import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Art", "Generated")
W, H = 320, 180

# 4x4 Bayer threshold map in (0,1)
BAYER = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) + 0.5) / 16.0

def bayer_map(h, w):
    return np.tile(BAYER, (h // 4 + 1, w // 4 + 1))[:h, :w]

def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))

# ---------------------------------------------------------------- generic helpers
def save(im, sub, name):
    p = os.path.join(OUT, sub)
    os.makedirs(p, exist_ok=True)
    im.save(os.path.join(p, name))

def canvas(color=(0, 0, 0)):
    im = Image.new("RGB", (W, H), color)
    return im, ImageDraw.Draw(im)

def blend_dither(im, A, color, k):
    """Where field A beats the Bayer threshold, mix pixel toward color by k (hard-edged dither)."""
    a = np.array(im).astype(float)
    h, w = a.shape[:2]
    full = np.zeros((h, w))
    ah, aw = A.shape
    full[:ah, :aw] = A
    m = full > bayer_map(h, w)
    a[m] = a[m] * (1 - k) + np.array(color, float) * k
    im.paste(Image.fromarray(a.astype(np.uint8)))

def vgrad(im, y0, y1, colors, x0=0, x1=W):
    """Vertical multi-stop gradient, quantised with ordered dithering."""
    a = np.array(im)
    ys = np.arange(y0, y1)[:, None] * np.ones((1, x1 - x0))
    t = (ys - y0) / max(1, y1 - y0 - 1) * (len(colors) - 1)
    lo = np.clip(np.floor(t), 0, len(colors) - 2).astype(int)
    fr = t - lo
    thr = bayer_map(y1 - y0, x1 - x0)
    # snap the colour ramp into few steps so the dither is visible
    idx = lo + (fr > thr)
    cols = np.array(colors, np.uint8)
    a[y0:y1, x0:x1] = cols[np.clip(idx, 0, len(colors) - 1)]
    im.paste(Image.fromarray(a))

def glow(im, cx, cy, r, color, strength=1.0, ry=None, steps=(0.28, 0.28, 0.3)):
    """Radial dithered light pool; a few passes give a banded falloff."""
    ry = ry or r
    ys, xs = np.mgrid[0:H, 0:W]
    d = np.sqrt(((xs - cx) / r) ** 2 + ((ys - cy) / ry) ** 2)
    f = np.clip(1 - d, 0, 1) * strength
    for i, k in enumerate(steps):
        blend_dither(im, np.clip(f * (1.6 - 0.45 * i), 0, 1.2) - 0.0 * i, color, k)

def fog(im, yc, thick, color, strength, seed, k=0.55, x0=0, x1=W):
    """Horizontal band of dithered fog with wobbling density."""
    rng = random.Random(seed)
    ph = [rng.random() * 6.28 for _ in range(4)]
    ys, xs = np.mgrid[0:H, 0:W]
    n = 0.55 + 0.2 * np.sin(xs / 23.0 + ph[0]) + 0.15 * np.sin(xs / 9.0 + ph[1] + ys / 7.0) \
        + 0.1 * np.sin(xs / 41.0 + ph[2])
    prof = np.clip(1 - np.abs(ys - (yc + 4 * np.sin(xs / 31.0 + ph[3]))) / thick, 0, 1)
    A = prof * n * strength
    A[:, :x0] = 0
    A[:, x1:] = 0
    blend_dither(im, A, color, k)
    blend_dither(im, A * 0.55, color, k * 0.8)

def stars(d, rng, n, ymax, cols=((120, 130, 160), (200, 205, 220), (80, 90, 120)), xmin=0):
    for _ in range(n):
        d.point((rng.randrange(xmin, W), rng.randrange(0, ymax)), fill=rng.choice(cols))

def tree(d, x, y, ang, ln, depth, rng, col, w=2):
    """Bare tree: recursive branches, 1-2 px lines."""
    if depth == 0 or ln < 3:
        return
    x2 = x + math.cos(ang) * ln
    y2 = y - math.sin(ang) * ln
    d.line([(round(x), round(y)), (round(x2), round(y2))], fill=col, width=w if depth > 2 else 1)
    for da in (-0.55, 0.5):
        tree(d, x2, y2, ang + da + rng.uniform(-0.25, 0.25), ln * rng.uniform(0.62, 0.78), depth - 1, rng, col, w)
    if rng.random() < 0.4:
        tree(d, x2, y2, ang + rng.uniform(-0.2, 0.2), ln * 0.55, depth - 2, rng, col, w)

def silhouette_person(d, x, y, h, col, sit=False):
    """Tiny person silhouette, feet at (x,y); height h px."""
    hd = max(2, h // 5)
    if sit:
        d.rectangle([x - hd, y - h // 2 - hd * 2, x + hd - 1, y - h // 2 - 1], fill=col)  # torso
        d.ellipse([x - hd, y - h // 2 - hd * 3 - 1, x + hd - 1, y - h // 2 - hd * 2 - 1], fill=col)
        d.rectangle([x - hd, y - h // 2 - 1, x + hd + 2, y - h // 2 + 1], fill=col)
        d.rectangle([x + hd + 1, y - h // 2 - 1, x + hd + 2, y], fill=col)
    else:
        d.ellipse([x - hd + 1, y - h, x + hd - 1, y - h + hd * 2 - 2], fill=col)
        d.rectangle([x - hd, y - h + hd * 2 - 2, x + hd - 1, y - h // 3], fill=col)
        d.rectangle([x - hd, y - h // 3, x - 1, y], fill=col)
        d.rectangle([x + 1 if hd > 1 else x, y - h // 3, x + hd - 1, y], fill=col)

def church(d, cx, base, s, col, win_col, lit_col=None, cross_col=None):
    """Church silhouette: tower with spire+cross on the left, gabled nave on the right."""
    S = lambda v: int(round(v * s))
    tw, th = S(18), S(62)
    # nave
    nx0, nx1 = cx + tw, cx + tw + S(58)
    d.rectangle([nx0, base - S(30), nx1, base], fill=col)
    d.polygon([(nx0, base - S(30)), (nx1, base - S(30)), ((nx0 + nx1) // 2 + S(4), base - S(46))], fill=col)
    d.polygon([(nx0, base - S(30)), ((nx0 + nx1) // 2 + S(4), base - S(46)), (nx0 + S(6), base - S(30))], fill=col)
    # buttresses
    for bx in range(nx0 + S(10), nx1, S(16)):
        d.rectangle([bx, base - S(26), bx + S(2), base], fill=lerp(col, win_col, 0.15))
    # tower + spire + cross
    d.rectangle([cx, base - th, cx + tw, base], fill=col)
    d.polygon([(cx - S(2), base - th), (cx + tw + S(2), base - th), (cx + tw // 2, base - th - S(26))], fill=col)
    cc = cross_col or col
    tx = cx + tw // 2
    top = base - th - S(26)
    d.line([(tx, top - S(9)), (tx, top)], fill=cc)
    d.line([(tx - S(3), top - S(6)), (tx + S(3), top - S(6))], fill=cc)
    # windows (faint) and belfry louvre
    wn = lerp(col, win_col, 0.7)
    for i in range(3):
        wx = nx0 + S(10) + i * S(17)
        d.rectangle([wx, base - S(22), wx + S(4), base - S(10)], fill=wn)
        d.polygon([(wx, base - S(22)), (wx + S(4), base - S(22)), (wx + S(2), base - S(27))], fill=wn)
    bx = cx + tw // 2
    d.rectangle([bx - S(3), base - th + S(6), bx + S(3), base - th + S(18)], fill=wn)
    d.polygon([(bx - S(3), base - th + S(6)), (bx + S(3), base - th + S(6)), (bx, base - th + S(1))], fill=wn)
    if lit_col:
        wx = nx0 + S(10) + S(17)
        d.rectangle([wx, base - S(21), wx + S(4), base - S(11)], fill=lit_col)
        d.polygon([(wx, base - S(22)), (wx + S(4), base - S(22)), (wx + S(2), base - S(27))], fill=lit_col)
        d.line([(wx + S(2), base - S(26)), (wx + S(2), base - S(11))], fill=col)
        d.line([(wx, base - S(16)), (wx + S(4), base - S(16))], fill=col)
    return (nx0 + S(10) + S(17) + S(2), base - S(16))

def vignette(im, strength=0.9, color=(2, 3, 6)):
    ys, xs = np.mgrid[0:H, 0:W]
    d = np.sqrt(((xs - W / 2) / (W / 2)) ** 2 + ((ys - H / 2) / (H / 2)) ** 2)
    A = np.clip((d - 0.65) / 0.7, 0, 1) * strength
    blend_dither(im, A, color, 0.5)
    blend_dither(im, A * 0.6, color, 0.5)

def candle_px(d, x, y, h=6, flame=True, wax=(210, 200, 170), shade=(150, 140, 120)):
    """Small candle seen from the side; base at y."""
    d.rectangle([x, y - h, x + 1, y], fill=wax)
    d.line([(x + 1, y - h), (x + 1, y)], fill=shade)
    if flame:
        d.point((x, y - h - 1), fill=(255, 235, 150))
        d.point((x, y - h - 2), fill=(255, 150, 40))

# ---------------------------------------------------------------- A) sprites
OUTLINE = (10, 8, 14, 255)

def new_sprite(w=16, h=16):
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)

def outline(im):
    """1px dark outline around opaque pixels, drawn into transparent neighbours only."""
    a = np.array(im)
    op = a[..., 3] > 0
    pad = np.pad(op, 1)
    nb = pad[:-2, 1:-1] | pad[2:, 1:-1] | pad[1:-1, :-2] | pad[1:-1, 2:]
    m = nb & ~op
    a[m] = OUTLINE
    return Image.fromarray(a)

def lever(on):
    im, d = new_sprite()
    d.rectangle([2, 10, 13, 13], fill=(88, 90, 100))
    d.line([(2, 10), (13, 10)], fill=(124, 126, 136))
    d.line([(2, 13), (13, 13)], fill=(56, 58, 68))
    for x in (3, 12):
        d.point((x, 11), fill=(40, 42, 50))
    d.rectangle([6, 8, 9, 10], fill=(64, 68, 80))
    if on:
        d.line([(8, 9), (13, 5)], fill=(150, 156, 168), width=1)
        d.line([(8, 10), (13, 6)], fill=(96, 100, 112), width=1)
        d.rectangle([12, 3, 14, 5], fill=(188, 150, 72))
        d.point((12, 3), fill=(255, 238, 170))
        d.point((15, 2), fill=(255, 210, 110))
        d.point((11, 2), fill=(255, 210, 110))
    else:
        d.line([(7, 9), (3, 3)], fill=(150, 156, 168), width=1)
        d.line([(8, 9), (4, 3)], fill=(96, 100, 112), width=1)
        d.rectangle([2, 1, 4, 3], fill=(188, 150, 72))
        d.point((2, 1), fill=(222, 190, 110))
    d.rectangle([7, 9, 8, 9], fill=(180, 184, 196))
    return outline(im)

def key():
    im, d = new_sprite()
    br, hi, lo = (190, 150, 60), (236, 204, 110), (120, 88, 36)
    d.ellipse([2, 4, 7, 9], outline=br, fill=None)
    d.ellipse([3, 5, 6, 8], outline=br, fill=lo)
    d.point((3, 5), fill=hi)
    d.point((4, 4), fill=hi)
    d.rectangle([8, 6, 14, 7], fill=br)
    d.line([(8, 6), (14, 6)], fill=hi)
    d.line([(8, 7), (14, 7)], fill=lo)
    d.rectangle([11, 8, 12, 10], fill=br)
    d.rectangle([14, 8, 14, 9], fill=br)
    d.point((11, 8), fill=hi)
    return outline(im)

def note():
    im, d = new_sprite()
    d.rectangle([3, 2, 12, 13], fill=(206, 188, 142))
    d.line([(12, 2), (12, 13)], fill=(170, 150, 108))
    d.line([(3, 13), (12, 13)], fill=(170, 150, 108))
    d.point((4, 3), fill=(228, 212, 168))
    for y, x1 in ((5, 10), (7, 9), (9, 10), (11, 7)):
        d.line([(5, y), (x1, y)], fill=(70, 52, 40))
    for x in (6, 8):
        d.point((x, 5), fill=(206, 188, 142))
    d.point((11, 13), fill=(140, 120, 88))
    return outline(im)

def poster():
    im, d = new_sprite()
    d.rectangle([2, 1, 13, 14], fill=(196, 188, 160))
    d.line([(13, 1), (13, 14)], fill=(150, 142, 118))
    d.line([(2, 14), (13, 14)], fill=(150, 142, 118))
    d.rectangle([4, 3, 11, 8], fill=(34, 32, 40))
    d.point((7, 5), fill=(70, 68, 80))
    d.rectangle([7, 4, 8, 5], fill=(60, 58, 70))
    d.rectangle([6, 6, 9, 8], fill=(52, 50, 60))
    for y, x1 in ((10, 11), (12, 9)):
        d.line([(4, y), (x1, y)], fill=(80, 70, 62))
    d.point((2, 1), fill=(140, 132, 110))
    return outline(im)

def journal():
    im, d = new_sprite()
    d.rectangle([2, 3, 13, 13], fill=(60, 40, 32))       # cover
    d.rectangle([2, 3, 6, 13], fill=(78, 52, 40))        # left half (slightly open book)
    d.line([(7, 3), (7, 13)], fill=(34, 22, 20))          # spine
    d.rectangle([8, 4, 13, 12], fill=(190, 174, 132))     # open page right
    for y in (6, 8, 10):
        d.line([(9, y), (12, y)], fill=(100, 84, 66))
    d.line([(8, 13), (13, 13)], fill=(34, 22, 20))
    d.line([(2, 3), (6, 3)], fill=(104, 72, 54))
    d.point((4, 7), fill=(150, 120, 70))
    d.point((4, 8), fill=(150, 120, 70))
    return outline(im)

def battery():
    im, d = new_sprite()
    d.rectangle([7, 1, 8, 2], fill=(170, 170, 176))
    d.rectangle([5, 3, 10, 14], fill=(54, 58, 68))
    d.line([(5, 3), (5, 14)], fill=(84, 90, 104))
    d.line([(10, 3), (10, 14)], fill=(34, 36, 44))
    d.rectangle([5, 7, 10, 10], fill=(150, 196, 140))
    d.line([(5, 7), (5, 10)], fill=(190, 226, 176))
    d.line([(10, 7), (10, 10)], fill=(98, 140, 92))
    d.line([(6, 12), (9, 12)], fill=(120, 124, 136))
    return outline(im)

def candle_sprite():
    im, d = new_sprite()
    d.ellipse([3, 11, 12, 14], fill=(110, 90, 50))           # holder dish
    d.line([(4, 12), (11, 12)], fill=(160, 134, 76))
    d.rectangle([6, 6, 9, 12], fill=(226, 216, 184))
    d.line([(9, 6), (9, 12)], fill=(160, 150, 120))
    d.point((6, 8), fill=(250, 244, 220))
    d.point((8, 7), fill=(240, 232, 200))                   # wax drip
    d.line([(7, 5), (7, 6)], fill=(40, 30, 28))              # wick
    d.rectangle([7, 2, 8, 4], fill=(255, 150, 36))
    d.point((7, 1), fill=(255, 190, 70))
    d.point((7, 3), fill=(255, 240, 160))
    d.point((7, 4), fill=(255, 240, 160))
    return outline(im)

def altar():
    im, d = new_sprite(48, 24)
    d.rectangle([2, 8, 45, 21], fill=(84, 86, 98))
    d.rectangle([1, 7, 46, 10], fill=(122, 124, 136))      # top slab
    d.line([(1, 10), (46, 10)], fill=(60, 62, 74))
    rng = random.Random(7)
    for _ in range(26):                                      # stone mottling
        x, y = rng.randrange(2, 46), rng.randrange(11, 21)
        d.point((x, y), fill=rng.choice([(100, 102, 114), (68, 70, 82)]))
    d.line([(2, 21), (45, 21)], fill=(50, 52, 62))
    d.rectangle([2, 19, 45, 21], fill=(60, 62, 74))
    # cloth: drapes over the top and down the front, ragged hem
    d.rectangle([14, 6, 33, 18], fill=(92, 32, 40))
    for x in range(14, 34):
        hem = 19 + (1 if x % 4 in (1, 2) else 0)
        d.line([(x, 18), (x, hem)], fill=(92, 32 + (x % 4 == 0) * 0, 40))
    for x in (17, 21, 25, 29):
        d.line([(x, 8), (x, 19)], fill=(66, 22, 30))
    for x in (19, 23, 27, 31):
        d.line([(x, 8), (x, 17)], fill=(116, 44, 52))
    d.line([(14, 6), (33, 6)], fill=(122, 48, 56))
    d.line([(14, 11), (33, 11)], fill=(150, 124, 70))      # faded gold trim
    # candles on the stone top
    for x, h in ((4, 4), (8, 5), (12, 3), (36, 3), (40, 5), (44, 4)):
        d.rectangle([x, 6 - h, x + 1, 6], fill=(220, 210, 176))
        d.point((x + 1, 6 - h + 1), fill=(160, 150, 124))
        d.point((x, 6 - h - 1), fill=(255, 236, 150))
        d.point((x, 6 - h - 2), fill=(255, 148, 38))
    d.rectangle([22, 2, 25, 5], fill=(230, 220, 188))     # tall central candle
    d.line([(25, 2), (25, 5)], fill=(160, 150, 124))
    d.point((23, 1), fill=(255, 236, 150))
    d.point((23, 0), fill=(255, 148, 38))
    return outline(im)

def door():
    """16x16 opaque planks + iron bands; column 15 is a copy of column 0 so it tiles seamlessly."""
    im = Image.new("RGBA", (16, 16), (0, 0, 0, 255))
    d = ImageDraw.Draw(im)
    rng = random.Random(21)
    woods = [(104, 70, 44), (92, 62, 40), (110, 76, 48)]
    for x in range(15):
        pl = (x - 2) // 5 if x >= 2 else -1          # plank index; seams at x = 2, 7, 12
        base = woods[pl % 3]
        seam = x in (2, 7, 12)
        for y in range(16):
            c = (44, 28, 20) if seam else base
            if not seam and (x + y * 3 + pl) % 7 == 0 and rng.random() < 0.7:
                c = lerp(c, (60, 38, 26), 0.6)       # grain
            if not seam and x in (3, 8, 13):
                c = lerp(c, (140, 100, 66), 0.25)    # lit edge
            d.point((x, y), fill=c + (255,))
    for y0 in (3, 11):                                  # iron bands across everything
        for x in range(15):
            d.point((x, y0), fill=(98, 102, 114, 255))
            d.point((x, y0 + 1), fill=(66, 70, 82, 255))
            d.point((x, y0 + 2), fill=(36, 38, 46, 255))
        for x in (4, 9, 14 - 0):
            if x < 15:
                d.point((x, y0 + 1), fill=(148, 152, 164, 255))
    a = np.array(im)
    a[:, 15] = a[:, 0]
    return Image.fromarray(a)

def sprites():
    save(lever(False), "Sprites", "lever_off.png")
    save(lever(True), "Sprites", "lever_on.png")
    save(key(), "Sprites", "key.png")
    save(note(), "Sprites", "note.png")
    save(poster(), "Sprites", "poster.png")
    save(journal(), "Sprites", "journal.png")
    save(battery(), "Sprites", "battery.png")
    save(candle_sprite(), "Sprites", "candle.png")
    save(altar(), "Sprites", "altar.png")
    save(door(), "Sprites", "door.png")

# ---------------------------------------------------------------- B) illustrations
def menu_background():
    """Burgundy / blood-red night: dark red sky, blood moon, near-black church with a faint red rim."""
    rng = random.Random(100)
    im, d = canvas()
    vgrad(im, 0, 135, [(8, 2, 4), (22, 4, 8), (44, 8, 12), (70, 14, 18)])
    stars(d, rng, 70, 90, cols=((110, 44, 46), (160, 80, 74), (70, 26, 30)))
    mx, my = 262, 44
    glow(im, mx, my, 62, (150, 28, 30), 0.8)
    d.ellipse([mx - 20, my - 20, mx + 20, my + 20], fill=(150, 26, 26))
    d.ellipse([mx - 16, my - 18, mx + 20, my + 20], fill=(176, 40, 34))
    for (cx, cy, r) in ((-8, -6, 5), (7, 8, 6), (-4, 12, 3), (10, -10, 3)):
        d.ellipse([mx + cx - r, my + cy - r, mx + cx + r, my + cy + r], fill=(132, 24, 24))
    # distant ridge + hill
    ridge = [(0, 128)] + [(x, 126 - int(5 * math.sin(x / 40.0) + 3 * math.sin(x / 13.0))) for x in range(0, W + 1, 4)] + [(W, H), (0, H)]
    d.polygon(ridge, fill=(24, 6, 10))
    hill = [(0, 150)]
    for x in range(0, W + 1, 2):
        hill.append((x, int(160 - 52 * math.exp(-((x - 225) / 85.0) ** 2) - 6 * math.sin(x / 17.0))))
    hill += [(W, H), (0, H)]
    d.polygon(hill, fill=(9, 3, 5))
    # church on the crest (near-black, faint red rim on the buttresses)
    church(d, 205, 112, 1.0, (8, 3, 5), (60, 14, 18), lit_col=(170, 50, 30), cross_col=(8, 3, 5))
    # graveyard fence + bare trees
    for x in range(150, 320, 7):
        d.line([(x, 118 + int((x - 150) * 0.03)), (x, 124 + int((x - 150) * 0.03))], fill=(8, 3, 5))
    for tx, ty, ln in ((172, 132, 20), (300, 122, 22), (330, 130, 18), (120, 142, 18), (34, 148, 22), (80, 152, 16)):
        tree(d, tx, ty, math.pi / 2 + rng.uniform(-0.2, 0.2), ln, 6, rng, (6, 2, 4))
    glow(im, 247, 94, 20, (190, 60, 30), 0.2, ry=14)       # faint window spill
    # red fog layers
    fog(im, 118, 14, (110, 24, 30), 0.9, 1, k=0.45)
    fog(im, 138, 18, (84, 16, 22), 0.9, 2, k=0.5)
    fog(im, 160, 24, (58, 10, 16), 1.0, 3, k=0.55)
    fog(im, 174, 14, (44, 8, 12), 1.0, 4, k=0.55)
    # left third darker/emptier
    ys, xs = np.mgrid[0:H, 0:W]
    A = np.clip((125 - xs) / 125.0, 0, 1) ** 0.7 * 1.25
    blend_dither(im, A, (4, 1, 2), 0.6)
    blend_dither(im, A * 0.8, (4, 1, 2), 0.6)
    # keep the middle third (buttons) calm and dark
    B = np.clip(1 - np.abs(xs - 160) / 70.0, 0, 1) * 0.8
    blend_dither(im, B, (6, 1, 3), 0.55)
    vignette(im, 0.7, color=(3, 1, 2))
    # a bit brighter so the burgundy reads on screen (the menu buttons are dark red too)
    arr = np.asarray(im.convert("RGB")).astype(np.float32) * 1.7
    im = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB").convert(im.mode)
    save(im, "Illustrations", "menu_background.png")

def prologue_window_rain():
    rng = random.Random(200)
    wx0, wy0, wx1, wy1 = 112, 28, 208, 134
    streaks = []
    for _ in range(170):
        streaks.append((rng.randrange(-6, W), rng.randrange(0, H), rng.randrange(8, 17), rng.choice((30, 60, 90)),
                        rng.random() < 0.35))
    drops = [(rng.randrange(wx0 - 6, wx1 + 6), rng.randrange(0, 2)) for _ in range(26)]
    glass = [(rng.randrange(wx0 + 4, wx1 - 4), rng.randrange(wy0 + 4, wy1 - 20), rng.randrange(6, 20)) for _ in range(9)]

    base, d0 = canvas()
    vgrad(base, 0, H, [(14, 18, 26), (20, 24, 34), (12, 15, 22)])
    d0 = ImageDraw.Draw(base)
    # siding / brick wall texture
    for y in range(0, H, 6):
        d0.line([(0, y), (W, y)], fill=(10, 13, 19))
        off = 0 if (y // 6) % 2 == 0 else 5
        for x in range(off, W, 10):
            d0.line([(x, y), (x, y + 5)], fill=(11, 14, 20))
    for _ in range(500):
        d0.point((rng.randrange(W), rng.randrange(H)), fill=(26, 30, 40))
    # window: interior light
    d0.rectangle([wx0 - 6, wy0 - 6, wx1 + 6, wy1 + 6], fill=(30, 32, 40))
    vgrad(base, wy0, wy1, [(70, 44, 24), (112, 72, 34), (86, 52, 26)], wx0, wx1)
    d0 = ImageDraw.Draw(base)
    glow(base, 160, 100, 40, (210, 140, 60), 0.5, ry=26)
    # interior silhouettes: curtain left, lamp shade, shelf
    d0.polygon([(wx0, wy0), (wx0 + 22, wy0), (wx0 + 14, wy1), (wx0, wy1)], fill=(40, 28, 24))
    d0.polygon([(wx1, wy0), (wx1 - 18, wy0), (wx1 - 10, wy1), (wx1, wy1)], fill=(40, 28, 24))
    for x in range(wx0 + 2, wx0 + 18, 4):
        d0.line([(x, wy0), (x - 2, wy1)], fill=(30, 20, 18))
    d0.rectangle([148, 98, 172, 134], fill=(48, 32, 24))    # chair back silhouette
    d0.rectangle([152, 82, 168, 98], fill=(52, 36, 26))
    # frame cross bars + frame
    d0.rectangle([wx0 + 46, wy0, wx0 + 49, wy1], fill=(30, 32, 40))
    d0.rectangle([wx0, wy0 + 50, wx1, wy0 + 53], fill=(30, 32, 40))
    d0.rectangle([wx0 - 6, wy0 - 6, wx1 + 6, wy0 - 1], fill=(36, 38, 48))
    d0.rectangle([wx0 - 6, wy0 - 6, wx0 - 1, wy1 + 6], fill=(36, 38, 48))
    d0.rectangle([wx1 + 1, wy0 - 6, wx1 + 6, wy1 + 6], fill=(36, 38, 48))
    d0.line([(wx0 - 6, wy0 - 6), (wx1 + 6, wy0 - 6)], fill=(58, 60, 72))
    # sill
    d0.rectangle([wx0 - 14, wy1 + 6, wx1 + 14, wy1 + 12], fill=(50, 52, 62))
    d0.line([(wx0 - 14, wy1 + 6), (wx1 + 14, wy1 + 6)], fill=(88, 92, 106))
    d0.rectangle([wx0 - 14, wy1 + 13, wx1 + 14, wy1 + 14], fill=(18, 20, 28))
    # warm light spilling onto the sill and drops
    glow(base, 160, wy1 + 8, 50, (200, 130, 60), 0.5, ry=10)
    d0 = ImageDraw.Draw(base)
    for dx, dy in drops:
        x = wx0 - 12 + (dx - wx0 + 12) % (wx1 - wx0 + 26)
        d0.point((x, wy1 + 5 - dy), fill=(150, 170, 200))
        d0.point((x, wy1 + 4 - dy), fill=(210, 220, 235))
    # glass streaks (static runs)
    for gx, gy, gl in glass:
        d0.line([(gx, gy), (gx, gy + gl)], fill=(150, 120, 90))
        d0.point((gx, gy + gl), fill=(210, 190, 160))
    # glass sheen (dithered) so the window feels wet
    ys, xs = np.mgrid[0:H, 0:W]
    A = np.zeros((H, W))
    A[wy0:wy1, wx0:wx1] = 0.18
    blend_dither(base, A, (150, 170, 200), 0.4)
    vignette(base, 0.8)
    for f in range(6):
        im = base.copy()
        d = ImageDraw.Draw(im)
        for sx, sy, ln, step, bright in streaks:
            y = (sy + f * step) % H
            col = (170, 188, 214) if bright else (84, 98, 126)
            for yy in (y, y - H):
                pts = [(sx + (i * 1) // 6, yy + i) for i in range(ln)]
                for px, py in pts:
                    if 0 <= px < W and 0 <= py < H:
                        d.point((px, py), fill=col)
        # sill splashes change per frame
        sr = random.Random(300 + f)
        for _ in range(14):
            x = sr.randrange(wx0 - 14, wx1 + 14)
            d.point((x, wy1 + 5), fill=(190, 205, 225))
            d.point((x + sr.choice((-2, 2)), wy1 + 3), fill=(120, 140, 170))
        save(im, "Illustrations", "prologue_window_rain_%d.png" % f)

def prologue_room_flyer():
    rng = random.Random(400)
    im, d = canvas()
    # wall + floor
    vgrad(im, 0, 128, [(14, 18, 32), (20, 26, 44), (16, 20, 34)])
    d.rectangle([0, 128, W, H], fill=(14, 12, 18))
    for x in range(-W, W * 2, 36):                       # floorboards
        d.line([(x, H), (x + (x - 160) // 3 + 40, 128)], fill=(10, 9, 14))
    d.line([(0, 128), (W, 128)], fill=(28, 30, 46))
    d.rectangle([0, 124, W, 127], fill=(24, 26, 40))
    # window (top right) with moonlight
    d.rectangle([228, 24, 294, 92], fill=(18, 24, 36))
    d.rectangle([232, 28, 290, 88], fill=(84, 112, 160))
    vgrad(im, 28, 88, [(70, 100, 150), (110, 140, 188), (80, 108, 156)], 232, 290)
    d = ImageDraw.Draw(im)
    d.rectangle([258, 28, 262, 88], fill=(20, 24, 38))
    d.rectangle([232, 56, 290, 60], fill=(20, 24, 38))
    d.rectangle([225, 92, 297, 96], fill=(34, 38, 54))
    for _ in range(12):
        d.point((rng.randrange(233, 289), rng.randrange(29, 56)), fill=(220, 230, 250))
    # moonlight beam across the floor/bed (dithered parallelogram)
    A = np.zeros((H, W))
    ys, xs = np.mgrid[0:H, 0:W]
    for (x0, x1) in ((232, 258), (263, 290)):
        # beam slants down-left from the window
        t = (ys - 60) / 100.0
        m = (xs >= x0 - t * 190 - 30) & (xs <= x1 - t * 190 - 30) & (ys > 60)
        A[m] = 0.3
    A[(ys < 90) & (xs > 215)] = 0
    A *= np.clip(1.05 - (ys - 60) / 140.0, 0.2, 1)
    blend_dither(im, A, (96, 126, 178), 0.5)
    blend_dither(im, A * 0.7, (130, 160, 210), 0.35)
    d = ImageDraw.Draw(im)
    # bed on the left, boy sits on the edge facing right
    d.rectangle([22, 100, 30, 142], fill=(34, 30, 36))      # headboard
    d.rectangle([22, 94, 30, 100], fill=(44, 38, 44))
    d.rectangle([30, 112, 176, 134], fill=(28, 32, 52))     # mattress/blanket
    d.rectangle([30, 108, 176, 114], fill=(52, 60, 92))     # blanket top highlight
    d.line([(30, 108), (176, 108)], fill=(70, 82, 120))
    d.rectangle([32, 100, 62, 110], fill=(78, 86, 118))     # pillow
    d.line([(32, 100), (62, 100)], fill=(112, 122, 156))
    d.rectangle([30, 134, 176, 142], fill=(22, 20, 28))     # bed base
    d.rectangle([32, 142, 36, 150], fill=(22, 20, 28))
    d.rectangle([170, 142, 174, 150], fill=(22, 20, 28))
    for x in range(40, 170, 22):                              # blanket folds
        d.line([(x, 114), (x + 6, 132)], fill=(20, 24, 42))
    # boy silhouette
    sil = (6, 7, 12)
    d.ellipse([172, 70, 188, 88], fill=sil)                    # head
    d.polygon([(168, 72), (176, 66), (186, 70), (184, 74)], fill=sil)  # hair tuft
    d.polygon([(170, 88), (190, 88), (194, 112), (164, 114)], fill=sil)  # torso (hunched)
    d.rectangle([164, 108, 196, 118], fill=sil)               # thighs
    d.rectangle([190, 108, 198, 142], fill=sil)               # shins hanging
    d.rectangle([194, 140, 206, 146], fill=sil)               # feet
    d.polygon([(184, 94), (204, 100), (204, 106), (182, 104)], fill=sil)   # arms to paper
    # the flyer: brightest spot
    glow(im, 206, 100, 26, (230, 230, 200), 0.55)
    d = ImageDraw.Draw(im)
    d.rectangle([203, 90, 215, 106], fill=(248, 246, 228))
    d.rectangle([206, 93, 212, 98], fill=(60, 60, 70))        # photo area
    for y in (100, 102, 104):
        d.line([(205, y), (213, y)], fill=(150, 146, 130))
    d.rectangle([200, 104, 205, 108], fill=sil)               # fingers
    d.rectangle([213, 104, 216, 107], fill=sil)
    # props: dresser, shelf, rug, toy shapes
    d.rectangle([232, 100, 290, 140], fill=(18, 16, 24))
    d.rectangle([230, 98, 292, 102], fill=(30, 28, 40))
    d.rectangle([238, 80, 250, 98], fill=(26, 28, 44))        # picture frame
    d.rectangle([260, 88, 268, 98], fill=(28, 24, 34))        # lamp base (off)
    d.rectangle([4, 20, 70, 60], fill=(22, 26, 42))           # wall poster silhouette
    d.rectangle([8, 24, 66, 56], fill=(26, 32, 52))
    d.ellipse([34, 30, 44, 40], fill=(40, 48, 74))
    vignette(im, 0.85)
    save(im, "Illustrations", "prologue_room_flyer.png")

def prologue_table():
    rng = random.Random(500)
    im, d = canvas((40, 28, 20))
    # planks running horizontally, 3 tones
    tones = [(66, 44, 28), (58, 38, 24), (72, 48, 30), (54, 36, 24)]
    y, i = 0, 0
    while y < H:
        ph = 30
        d.rectangle([0, y, W, y + ph - 1], fill=tones[i % 4])
        d.line([(0, y + ph - 1), (W, y + ph - 1)], fill=(24, 16, 12))
        for _ in range(26):
            gx, gy = rng.randrange(W), y + rng.randrange(2, ph - 2)
            d.line([(gx, gy), (gx + rng.randrange(10, 40), gy)], fill=lerp(tones[i % 4], (30, 20, 14), 0.5))
        for _ in range(2):
            kx, ky = rng.randrange(20, W - 20), y + rng.randrange(8, ph - 8)
            d.ellipse([kx - 3, ky - 2, kx + 3, ky + 2], outline=(36, 24, 16))
        y += ph
        i += 1
    for x in (96, 230):
        d.line([(x, 0), (x, H)], fill=(24, 16, 12))      # plank joints are rare vertical cuts
    # lamp pool top-right, vignette elsewhere
    glow(im, 215, 60, 190, (230, 160, 70), 0.85, ry=130)
    vignette(im, 1.0, (2, 2, 4))
    d = ImageDraw.Draw(im)
    # paper packet (rotated slightly)
    cx, cy = 150, 98
    ang = math.radians(-8)
    def rot(px, py):
        return (cx + px * math.cos(ang) - py * math.sin(ang), cy + px * math.sin(ang) + py * math.cos(ang))
    sh = [rot(px + 4, py + 5) for px, py in ((-44, -30), (44, -30), (44, 30), (-44, 30))]
    d.polygon(sh, fill=(24, 16, 12))
    pk = [rot(px, py) for px, py in ((-44, -30), (44, -30), (44, 30), (-44, 30))]
    d.polygon(pk, fill=(204, 188, 148))
    flap = [rot(px, py) for px, py in ((-44, -30), (44, -30), (0, 4))]
    d.polygon(flap, fill=(224, 208, 166))
    d.line([rot(-44, -30), rot(0, 4), rot(44, -30)], fill=(150, 134, 100))
    d.line([rot(-44, 30), rot(-8, 0)], fill=(168, 152, 118))
    d.line([rot(44, 30), rot(8, 0)], fill=(168, 152, 118))
    for pts in (pk + [pk[0]],):
        d.line(pts, fill=(130, 114, 84))
    # seal: ring + cross on a muted wax disc
    sx, sy = rot(0, 4)
    sx, sy = round(sx), round(sy)
    d.ellipse([sx - 10, sy - 10, sx + 10, sy + 10], fill=(104, 44, 34))
    d.ellipse([sx - 10, sy - 10, sx + 10, sy + 10], outline=(70, 28, 24))
    d.ellipse([sx - 7, sy - 7, sx + 7, sy + 7], outline=(150, 76, 56))
    d.rectangle([sx - 1, sy - 5, sx + 1, sy + 5], fill=(150, 76, 56))
    d.rectangle([sx - 4, sy - 2, sx + 4, sy], fill=(150, 76, 56))
    d.point((sx - 6, sy - 6), fill=(180, 100, 74))
    # cup (top-down): ring, dark tea, handle
    qx, qy = 238, 118
    d.ellipse([qx - 14, qy - 11, qx + 18, qy + 15], fill=(20, 14, 12))        # shadow
    d.ellipse([qx - 16, qy - 16, qx + 16, qy + 16], fill=(186, 178, 160))
    d.ellipse([qx - 16, qy - 16, qx + 16, qy + 16], outline=(120, 112, 98))
    d.rectangle([qx + 15, qy - 4, qx + 24, qy + 4], outline=(186, 178, 160))
    d.rectangle([qx + 15, qy - 3, qx + 23, qy + 3], outline=(150, 142, 126))
    d.ellipse([qx - 12, qy - 12, qx + 12, qy + 12], fill=(62, 40, 24))
    d.arc([qx - 9, qy - 9, qx + 9, qy + 9], 200, 290, fill=(120, 84, 48))
    d.point((qx - 6, qy - 6), fill=(190, 150, 90))
    # dried herbs scattered
    for _ in range(70):
        hx = int(rng.gauss(120, 55))
        hy = int(rng.gauss(150, 14))
        if rng.random() < 0.3:
            hx, hy = rng.randrange(60, 300), rng.randrange(20, 170)
        if 0 <= hx < W - 4 and 0 <= hy < H - 3 and not (100 < hx < 200 and 66 < hy < 130):
            c = rng.choice([(104, 112, 56), (78, 90, 44), (126, 118, 70), (60, 66, 36)])
            if rng.random() < 0.5:
                d.line([(hx, hy), (hx + rng.randrange(2, 5), hy + rng.randrange(-2, 3))], fill=c)
            else:
                d.point((hx, hy), fill=c)
                d.point((hx + 1, hy), fill=c)
    # candle-end lamp rim
    d.ellipse([268, 10, 290, 30], fill=(230, 170, 80))
    d.ellipse([272, 14, 286, 26], fill=(255, 226, 150))
    glow(im, 279, 20, 30, (255, 200, 110), 0.7)
    save(im, "Illustrations", "prologue_table.png")

def stone_floor(d, y0, rng, c1=(30, 28, 34), c2=(22, 20, 26), vp_x=160):
    """Perspective-ish flagstone floor from y0 to bottom."""
    d.rectangle([0, y0, W, H], fill=c1)
    y, step = y0, 5
    while y < H:
        d.line([(0, y), (W, y)], fill=c2)
        y += step
        step += 2
    for k in range(-14, 15):
        d.line([(vp_x + k * 12, y0), (vp_x + k * 46, H)], fill=c2)

def ending_leader_altar():
    rng = random.Random(600)
    im, d = canvas((8, 8, 12))
    vgrad(im, 0, 112, [(6, 6, 10), (16, 14, 20), (26, 20, 24)])
    d = ImageDraw.Draw(im)
    # back wall arches
    for ax in (40, 160, 280):
        d.rectangle([ax - 26, 40, ax + 26, 112], fill=(22, 20, 26))
        d.ellipse([ax - 26, 14, ax + 26, 66], fill=(22, 20, 26))
        d.rectangle([ax - 20, 50, ax + 20, 112], fill=(10, 9, 14))
        d.ellipse([ax - 20, 28, ax + 20, 72], fill=(10, 9, 14))
    for x in (96, 224):
        d.rectangle([x - 5, 0, x + 5, 112], fill=(30, 26, 32))
        d.line([(x - 5, 0), (x - 5, 112)], fill=(44, 38, 40))
    stone_floor(d, 112, rng, (30, 24, 28), (20, 16, 20))
    # large window with a cross shape behind the altar
    d.rectangle([150, 20, 170, 62], fill=(30, 36, 52))
    d.ellipse([150, 12, 170, 32], fill=(30, 36, 52))
    d.rectangle([158, 14, 162, 62], fill=(8, 8, 12))
    d.rectangle([152, 30, 168, 34], fill=(8, 8, 12))
    # altar
    d.rectangle([84, 100, 236, 128], fill=(52, 46, 52))
    d.rectangle([80, 96, 240, 102], fill=(84, 76, 80))
    d.rectangle([112, 100, 208, 134], fill=(80, 28, 34))      # cloth
    for x in range(116, 208, 12):
        d.line([(x, 102), (x, 134)], fill=(56, 18, 26))
    d.rectangle([84, 128, 236, 136], fill=(32, 28, 34))
    # candles (altar + floor), glow behind everything else
    spots = []
    for x in range(88, 238, 11):
        spots.append((x, 96, rng.randrange(5, 12)))
    for x in (40, 70, 250, 280, 24, 296):
        spots.append((x, 150 + rng.randrange(-6, 10), rng.randrange(6, 14)))
    for x, y, _ in spots:
        glow(im, x, y - 8, 36, (240, 150, 60), 0.35, ry=26, steps=(0.22, 0.22))
    glow(im, 160, 90, 130, (230, 130, 50), 0.5, ry=70)
    d = ImageDraw.Draw(im)
    for x, y, h in spots:
        candle_px(d, x, y, h)
    # the hooded leader, seen from behind, tall; rim-lit edges
    sil = (3, 3, 6)
    lx, ly = 160, 150
    d.polygon([(lx - 22, ly + 14), (lx - 14, ly - 40), (lx - 9, ly - 70), (lx - 7, ly - 82),
               (lx, ly - 90), (lx + 7, ly - 82), (lx + 9, ly - 70), (lx + 14, ly - 40), (lx + 22, ly + 14)], fill=sil)
    d.ellipse([lx - 9, ly - 92, lx + 9, ly - 68], fill=sil)
    d.line([(lx - 9, ly - 70), (lx - 14, ly - 40), (lx - 22, ly + 14)], fill=(150, 76, 34))
    d.line([(lx + 9, ly - 70), (lx + 14, ly - 40), (lx + 22, ly + 14)], fill=(150, 76, 34))
    d.line([(lx - 3, ly - 96), (lx - 8, ly - 82)], fill=(120, 60, 30))
    d.line([(lx - 18, ly - 54), (lx - 22, ly - 20)], fill=sil, width=3)    # raised arms (sleeves)
    d.line([(lx + 18, ly - 54), (lx + 22, ly - 20)], fill=sil, width=3)
    d.polygon([(lx - 12, ly - 56), (lx - 24, ly - 40), (lx - 22, ly - 20), (lx - 14, ly - 40)], fill=sil)
    d.polygon([(lx + 12, ly - 56), (lx + 24, ly - 40), (lx + 22, ly - 20), (lx + 14, ly - 40)], fill=sil)
    # robe folds
    for off in (-8, 0, 8):
        d.line([(lx + off, ly - 40), (lx + off * 2, ly + 14)], fill=(10, 8, 12))
    # floor shadow
    d.ellipse([lx - 34, ly + 8, lx + 34, ly + 20], fill=(3, 3, 6))
    fog(im, 168, 12, (60, 44, 40), 0.6, 6, k=0.4)
    vignette(im, 1.0, (2, 2, 4))
    save(im, "Illustrations", "ending_leader_altar.png")

def ending_cult_altar():
    rng = random.Random(700)
    im, d = canvas((8, 10, 14))
    vgrad(im, 0, 118, [(6, 8, 12), (14, 18, 24), (22, 26, 34)])
    d = ImageDraw.Draw(im)
    # nave pillars receding
    for i, x in enumerate((30, 62, 258, 290)):
        w = 8 + (i % 2 == 0) * 2
        d.rectangle([x - w, 0, x + w, 120], fill=(20, 24, 32))
        d.line([(x - w, 0), (x - w, 120)], fill=(34, 40, 52))
    stone_floor(d, 118, rng, (24, 28, 36), (14, 18, 24))
    # pews silhouettes left/right
    for side in (0, 1):
        for k in range(3):
            y = 138 + k * 14
            xs = (0, 78 - k * 6) if side == 0 else (242 + k * 6, W)
            d.rectangle([xs[0], y, xs[1], y + 7], fill=(8, 8, 12))
            d.rectangle([xs[0], y - 6, xs[1], y - 4], fill=(10, 10, 14))
    # soft pale light cone from above
    ys, xs = np.mgrid[0:H, 0:W]
    top, bot = 70, 40 + 0
    half = 18 + (ys / H) * 70
    cone = np.abs(xs - 160) < half
    A = np.where(cone, 0.8 * np.clip(1 - np.abs(xs - 160) / np.maximum(half, 1), 0, 1) ** 0.8, 0)
    A *= np.clip(1.2 - ys / 190.0, 0, 1)
    blend_dither(im, A, (170, 190, 200), 0.4)
    blend_dither(im, A * 0.8, (210, 224, 226), 0.35)
    glow(im, 160, 128, 100, (180, 200, 206), 0.7, ry=30)
    d = ImageDraw.Draw(im)
    # altar: empty, with white cloth, symmetrical
    d.rectangle([100, 100, 220, 130], fill=(66, 74, 86))
    d.rectangle([94, 94, 226, 102], fill=(120, 130, 142))
    d.line([(94, 94), (226, 94)], fill=(180, 190, 196))
    d.rectangle([122, 102, 198, 134], fill=(196, 204, 206))   # pale cloth
    for x in range(126, 198, 10):
        d.line([(x, 104), (x, 134)], fill=(150, 160, 164))
    d.rectangle([100, 130, 220, 138], fill=(34, 38, 48))
    # candles symmetric, flames pale-warm
    for dx in (14, 30, 46, 62, 78, 94):
        for sgn in (-1, 1):
            x = 160 + sgn * dx - 1
            h = 7 if dx in (14, 46, 78) else 4
            candle_px(d, x, 94, h, wax=(224, 226, 214), shade=(160, 166, 160))
            d.point((x, 94 - h - 1), fill=(255, 244, 190))
            d.point((x, 94 - h - 2), fill=(255, 190, 90))
    # cross shape faintly on the back wall
    d.rectangle([158, 24, 162, 64], fill=(30, 36, 46))
    d.rectangle([148, 34, 172, 38], fill=(30, 36, 46))
    fog(im, 150, 14, (150, 168, 176), 0.8, 8, k=0.4)
    vignette(im, 0.9, (3, 4, 8))
    save(im, "Illustrations", "ending_cult_altar.png")

def ending_city_dawn():
    rng = random.Random(800)
    im, d = canvas()
    hor = 104
    vgrad(im, 0, hor + 1, [(34, 26, 44), (90, 38, 50), (170, 62, 44), (230, 120, 56), (248, 176, 84)])
    d = ImageDraw.Draw(im)
    stars(d, rng, 40, 30, cols=((120, 100, 130), (170, 150, 160)))
    # sun rising behind the skyline
    glow(im, 200, hor, 110, (255, 190, 90), 0.8, ry=70)
    d = ImageDraw.Draw(im)
    d.pieslice([184, hor - 16, 216, hor + 16], 180, 360, fill=(255, 224, 140))
    # thin cloud streaks
    for y in (30, 46, 62, 78):
        for _ in range(3):
            x = rng.randrange(0, W - 80)
            d.line([(x, y), (x + rng.randrange(30, 80), y)], fill=lerp((90, 38, 50), (230, 120, 56), y / 100.0))
    # far skyline then near skyline
    for layer, (col, base, hmin, hmax, litc) in enumerate(((  (70, 36, 52), hor, 6, 22, None),
                                                          (  (30, 22, 36), hor + 2, 10, 38, (240, 190, 100)))):
        x = 0
        while x < W:
            w = rng.randrange(8, 20)
            h = rng.randrange(hmin, hmax)
            if layer == 1 and 120 < x < 250:
                h = int(h * 1.2) if rng.random() < 0.3 else h
            d.rectangle([x, base - h, x + w, base], fill=col)
            if rng.random() < 0.3:
                d.rectangle([x + w // 2, base - h - 5, x + w // 2 + 1, base - h], fill=col)   # antenna
            if rng.random() < 0.2:
                d.polygon([(x, base - h), (x + w, base - h), (x + w // 2, base - h - 7)], fill=col)
            if litc:
                for _ in range(rng.randrange(0, 4)):
                    wx, wy = x + rng.randrange(1, max(2, w - 1)), base - rng.randrange(3, max(4, h))
                    d.point((wx, wy), fill=litc)
            x += w + rng.randrange(0, 3)
    # ground: dark fields
    d.rectangle([0, hor + 2, W, H], fill=(22, 16, 22))
    vgrad(im, hor + 2, H, [(70, 34, 36), (36, 22, 26), (16, 12, 18)])
    d = ImageDraw.Draw(im)
    # long road in perspective to the city
    d.polygon([(158, hor + 2), (164, hor + 2), (240, H), (80, H)], fill=(38, 30, 36))
    d.line([(158, hor + 2), (80, H)], fill=(120, 70, 50))
    d.line([(164, hor + 2), (240, H)], fill=(120, 70, 50))
    for i in range(9):
        t0, t1 = (i / 9.0) ** 1.6, ((i + 0.45) / 9.0) ** 1.6
        y0, y1 = hor + 2 + t0 * (H - hor - 2), hor + 2 + t1 * (H - hor - 2)
        w0, w1 = 0.5 + t0 * 3, 0.5 + t1 * 3
        d.polygon([(161 - w0, y0), (161 + w0, y0), (161 + w1 + t1 * 4, y1), (161 - w1 - t1 * 4, y1)], fill=(150, 96, 60))
    # fence posts and trees along the road
    for i in range(10):
        t = (i / 10.0) ** 1.5
        y = hor + 2 + t * (H - hor)
        for sgn in (-1, 1):
            x = 161 + sgn * (6 + t * 95)
            hh = 3 + t * 16
            d.line([(x, y), (x, y - hh)], fill=(12, 8, 14), width=1 + int(t * 2))
    for tx, ty in ((20, 140), (300, 144), (44, 118), (276, 118)):
        tree(d, tx, ty, math.pi / 2 + rng.uniform(-0.15, 0.15), 22, 6, rng, (10, 7, 12))
    fog(im, hor + 6, 8, (230, 150, 90), 0.8, 9, k=0.45)
    # the lone walker, small, heading toward the city
    silhouette_person(d, 160, 150, 12, (6, 4, 8))
    d.line([(160, 151), (166, 152)], fill=(6, 4, 8))
    vignette(im, 0.6, (6, 4, 8))
    save(im, "Illustrations", "ending_city_dawn.png")

def police_car(d, x, y, col=(30, 34, 44)):
    """Side-on sedan, ~64x24, no markings."""
    d.rectangle([x, y + 8, x + 64, y + 20], fill=col)
    d.polygon([(x + 12, y + 8), (x + 20, y), (x + 46, y), (x + 54, y + 8)], fill=col)
    d.polygon([(x + 16, y + 8), (x + 22, y + 2), (x + 32, y + 2), (x + 32, y + 8)], fill=(56, 70, 92))
    d.polygon([(x + 35, y + 8), (x + 35, y + 2), (x + 45, y + 2), (x + 50, y + 8)], fill=(56, 70, 92))
    d.rectangle([x, y + 13, x + 64, y + 14], fill=(210, 214, 220))     # pale stripe
    d.line([(x, y + 8), (x + 64, y + 8)], fill=(60, 66, 80))
    for wx in (x + 14, x + 50):
        d.ellipse([wx - 6, y + 14, wx + 6, y + 26], fill=(8, 8, 10))
        d.ellipse([wx - 3, y + 17, wx + 3, y + 23], fill=(70, 74, 84))
    d.rectangle([x + 30, y - 3, x + 40, y], fill=(40, 42, 54))        # light bar
    d.rectangle([x + 30, y - 3, x + 34, y], fill=(70, 120, 255))
    d.rectangle([x + 36, y - 3, x + 40, y], fill=(255, 70, 60))
    d.rectangle([x + 62, y + 10, x + 64, y + 12], fill=(250, 240, 180))  # headlight

def ending_police_church():
    rng = random.Random(900)
    im, d = canvas()
    vgrad(im, 0, 120, [(58, 64, 76), (96, 104, 114), (140, 146, 150), (170, 172, 168)])
    d = ImageDraw.Draw(im)
    # clouds
    for _ in range(18):
        x, y = rng.randrange(-20, W), rng.randrange(6, 60)
        d.ellipse([x, y, x + rng.randrange(30, 80), y + rng.randrange(4, 9)], fill=lerp((96, 104, 114), (140, 146, 150), rng.random()))
    # hill + church
    hill = [(0, 130)] + [(x, int(128 - 14 * math.exp(-((x - 120) / 90.0) ** 2))) for x in range(0, W + 1, 4)] + [(W, H), (0, H)]
    d.polygon(hill, fill=(54, 58, 66))
    church(d, 84, 116, 1.15, (36, 40, 50), (58, 64, 76), lit_col=(150, 160, 170), cross_col=(36, 40, 50))
    for tx, ty in ((24, 130), (240, 120), (280, 126)):
        tree(d, tx, ty, math.pi / 2 + rng.uniform(-0.2, 0.2), 24, 6, rng, (30, 34, 42))
    fog(im, 120, 12, (150, 156, 160), 0.9, 10, k=0.5)
    # ground and gravel yard
    d.rectangle([0, 128, W, H], fill=(52, 56, 62))
    vgrad(im, 128, H, [(70, 74, 80), (46, 50, 58), (30, 34, 42)])
    d = ImageDraw.Draw(im)
    for _ in range(300):
        d.point((rng.randrange(W), rng.randrange(130, H)), fill=rng.choice([(86, 90, 96), (34, 38, 46)]))
    d.rectangle([0, 150, W, 152], fill=(40, 44, 52))                     # road edge
    # police car front-right, with flashing glow
    cx, cy = 168, 140
    glow(im, cx + 35, cy - 2, 70, (60, 110, 255), 0.55, ry=40)
    glow(im, cx + 42, cy - 2, 70, (255, 60, 50), 0.45, ry=40)
    d = ImageDraw.Draw(im)
    d.ellipse([cx - 2, cy + 22, cx + 66, cy + 30], fill=(20, 22, 28))
    police_car(d, cx, cy)
    glow(im, cx + 32, cy - 2, 16, (140, 180, 255), 0.9)
    glow(im, cx + 38, cy - 2, 16, (255, 120, 100), 0.7)
    d = ImageDraw.Draw(im)
    d.rectangle([cx + 30, cy - 3, cx + 34, cy], fill=(150, 190, 255))
    d.rectangle([cx + 36, cy - 3, cx + 40, cy], fill=(255, 110, 90))
    # small silhouettes (tinted by the lights)
    for x, y, h in ((110, 146, 17), (122, 148, 14), (136, 147, 16), (268, 150, 15)):
        silhouette_person(d, x, y, h, (14, 16, 22))
    # church gate
    d.rectangle([60, 124, 62, 150], fill=(22, 24, 30))
    d.rectangle([100, 124, 102, 150], fill=(22, 24, 30))
    d.line([(60, 126), (102, 126)], fill=(22, 24, 30))
    vignette(im, 0.6, (14, 16, 22))
    save(im, "Illustrations", "ending_police_church.png")

def ending_asylum_room():
    rng = random.Random(1000)
    im, d = canvas((210, 216, 220))
    vgrad(im, 0, 130, [(196, 204, 210), (214, 220, 224), (204, 210, 216)])
    d = ImageDraw.Draw(im)
    d.rectangle([0, 130, W, H], fill=(170, 178, 184))
    vgrad(im, 130, H, [(176, 184, 190), (150, 158, 166)])
    d = ImageDraw.Draw(im)
    for y in range(138, H, 14):                                  # floor tiles
        d.line([(0, y), (W, y)], fill=(140, 148, 156))
    for x in range(0, W, 40):
        d.line([(x, 130), (x - (160 - x) // 2, H)], fill=(146, 154, 162))
    d.rectangle([0, 126, W, 130], fill=(150, 158, 166))           # skirting
    # wall panel lines
    for x in (80, 240):
        d.line([(x, 0), (x, 126)], fill=(180, 188, 194))
    # barred window
    wx0, wy0, wx1, wy1 = 222, 26, 270, 66
    d.rectangle([wx0 - 4, wy0 - 4, wx1 + 4, wy1 + 4], fill=(150, 158, 166))
    vgrad(im, wy0, wy1, [(150, 168, 190), (214, 224, 232)], wx0, wx1)
    d = ImageDraw.Draw(im)
    for x in range(wx0 + 6, wx1, 10):
        d.rectangle([x, wy0, x + 2, wy1], fill=(70, 76, 88))
        d.point((x, wy0 + 4), fill=(110, 116, 128))
    d.rectangle([wx0, wy0 + 18, wx1, wy0 + 20], fill=(70, 76, 88))
    d.rectangle([wx0 - 6, wy1 + 4, wx1 + 6, wy1 + 7], fill=(180, 188, 194))
    # dithered cold light patch from the window (flat, faint)
    A = np.zeros((H, W))
    ys, xs = np.mgrid[0:H, 0:W]
    m = (ys > 70) & (ys < 150) & (xs > 170 - (ys - 70) * 0.6) & (xs < 250 - (ys - 70) * 0.6) & (ys > 68)
    A[m] = 0.5
    blend_dither(im, A, (236, 242, 246), 0.35)
    d = ImageDraw.Draw(im)
    # door on the left with small slot
    d.rectangle([14, 38, 62, 128], fill=(184, 192, 198))
    d.rectangle([18, 42, 58, 128], fill=(196, 204, 208))
    d.rectangle([34, 54, 44, 60], fill=(70, 76, 88))
    d.rectangle([50, 90, 53, 94], fill=(110, 116, 126))
    # bed (right-centre), white linens
    d.rectangle([100, 110, 214, 120], fill=(120, 126, 136))         # frame
    d.rectangle([104, 120, 108, 140], fill=(108, 114, 124))
    d.rectangle([206, 120, 210, 140], fill=(108, 114, 124))
    d.rectangle([100, 96, 214, 112], fill=(236, 238, 238))          # mattress
    d.line([(100, 96), (214, 96)], fill=(250, 250, 250))
    d.line([(100, 112), (214, 112)], fill=(176, 182, 190))
    d.rectangle([104, 88, 130, 98], fill=(246, 246, 246))             # pillow
    d.line([(104, 98), (130, 98)], fill=(186, 192, 198))
    for x in range(140, 212, 16):
        d.line([(x, 98), (x, 111)], fill=(204, 208, 212))
    d.rectangle([98, 82, 102, 120], fill=(120, 126, 136))             # headboard bars
    # small silhouette sitting on the bed, head bowed
    sil = (56, 62, 76)
    d.polygon([(158, 100), (176, 100), (178, 76), (160, 76)], fill=sil)   # torso
    d.ellipse([158, 62, 176, 80], fill=sil)                             # head
    d.rectangle([158, 96, 188, 104], fill=sil)                          # thighs
    d.rectangle([184, 98, 190, 124], fill=sil)                          # shins
    d.rectangle([186, 122, 196, 126], fill=sil)
    d.line([(166, 82), (166, 94)], fill=(40, 46, 58))
    # small bedside stool, shadow
    d.ellipse([140, 126, 226, 138], fill=(140, 148, 156))
    d.rectangle([258, 100, 290, 108], fill=(130, 138, 148))
    d.rectangle([260, 108, 263, 128], fill=(130, 138, 148))
    d.rectangle([285, 108, 288, 128], fill=(130, 138, 148))
    # flat cold vignette
    blend_dither(im, np.clip((np.abs(np.mgrid[0:H, 0:W][1] - 160) - 110) / 80.0, 0, 1) * 0.6, (120, 130, 142), 0.3)
    save(im, "Illustrations", "ending_asylum_room.png")

def main():
    sprites()
    menu_background()
    prologue_window_rain()
    prologue_room_flyer()
    prologue_table()
    ending_leader_altar()
    ending_cult_altar()
    ending_city_dawn()
    ending_police_church()
    ending_asylum_room()
    print("done ->", OUT)

if __name__ == "__main__":
    main()
