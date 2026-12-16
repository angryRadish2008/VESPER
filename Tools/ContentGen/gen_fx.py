# Спрайти для бою з Наставником (акт III): коло атаки, куля, сердечко здоров'я.
# Усі білі — колір задається в Unity (CultLeaderBoss / BossFightHUD).
# Піксель-арт, як і решта гри (імпорт: 16 px на одиницю, без розмиття).
#
# Запуск із кореня проєкту:  python3 Tools/ContentGen/gen_fx.py
import math
import os

from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Art", "Generated", "Sprites")


def fx_circle(size=48):
    """Коло атаки: напівпрозоре всередині, яскравий обідок, кільця-руни."""
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    px = img.load()
    c = (size - 1) / 2.0
    r = size / 2.0
    for y in range(size):
        for x in range(size):
            d = math.hypot(x - c, y - c) / r       # 0 у центрі, 1 на краю
            if d > 1.0:
                continue
            a = 70 + int(60 * d * d)                # усередині — слабо, до краю — щільніше
            if d > 0.86:
                a = 255                             # обідок
            elif 0.6 < d < 0.66:
                a = 170                             # внутрішнє кільце
            elif d < 0.08:
                a = 140
            px[x, y] = (255, 255, 255, a)
    # хрест-руна в центрі
    for i in range(-6, 7):
        for t in (0,):
            px[int(c) + i, int(c) + t] = (255, 255, 255, 190)
            px[int(c) + t, int(c) + i] = (255, 255, 255, 190)
    return img


def fx_orb(size=12):
    """Куля: світле ядро, темніший край."""
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    px = img.load()
    c = (size - 1) / 2.0
    r = size / 2.0
    for y in range(size):
        for x in range(size):
            d = math.hypot(x - c, y - c) / r
            if d > 1.0:
                continue
            if d < 0.35:
                v, a = 255, 255
            elif d < 0.7:
                v, a = 215, 255
            else:
                v, a = 150, 200
            px[x, y] = (v, v, v, a)
    # відблиск
    px[int(c) - 2, int(c) - 2] = (255, 255, 255, 255)
    return img


HEART = [
    ".XX...XX.",
    "XXXX.XXXX",
    "XXXXXXXXX",
    "XXXXXXXXX",
    ".XXXXXXX.",
    "..XXXXX..",
    "...XXX...",
    "....X....",
]


def fx_heart():
    w, h = len(HEART[0]), len(HEART)
    img = Image.new("RGBA", (w + 2, h + 2), (0, 0, 0, 0))
    px = img.load()
    for y, row in enumerate(HEART):
        for x, ch in enumerate(row):
            if ch == "X":
                px[x + 1, y + 1] = (255, 255, 255, 255)
    # темний контур
    out = img.copy()
    opx = out.load()
    for y in range(h + 2):
        for x in range(w + 2):
            if px[x, y][3]:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w + 2 and 0 <= ny < h + 2 and px[nx, ny][3]:
                    opx[x, y] = (40, 40, 40, 255)
                    break
    return out


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, img in (("fx_circle", fx_circle()), ("fx_orb", fx_orb()), ("fx_heart", fx_heart())):
        path = os.path.join(OUT, name + ".png")
        img.save(path)
        print("saved", path)


if __name__ == "__main__":
    main()
