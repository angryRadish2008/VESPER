# Генерує Assets/Sprites/VisionCone.png: той самий трикутник конуса зору,
# але з м'якими (розмитими) краями, як у світла ліхтаря.
# Форма, розмір і .meta не змінюються, тому колайдер і логіка зору ворогів лишаються як були.
#
# Запуск із кореня проєкту:  python3 Tools/ContentGen/gen_vision_cone.py
import os
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Sprites", "VisionCone.png")

SIZE = 256
APEX_X, APEX_Y = 127.5, 33.5      # вершина трикутника (де стоїть ворог), y — згори
BASE_Y = 255.5                    # нижній край (дальня межа зору)
HALF_WIDTH_AT_BASE = 128.0

SIDE_SOFT_FROM = 0.62   # з якої частки ширини починають розмиватися бокові краї (0..1)
FAR_SOFT_FROM = 0.72    # з якої частки довжини починає згасати дальній край (0..1)
NEAR_SOFT_TO = 0.05     # біля самої вершини конус плавно з'являється
CORE_ALPHA = 1.0        # непрозорість середини (колір і прозорість задає FieldOfView)


def smooth(edge0, edge1, x):
    if edge1 == edge0:
        return 1.0 if x >= edge1 else 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def main():
    img = Image.new("RGBA", (SIZE, SIZE), (255, 255, 255, 0))
    px = img.load()
    length = BASE_Y - APEX_Y
    for y in range(SIZE):
        cy = y + 0.5
        t = (cy - APEX_Y) / length          # 0 біля ворога, 1 на дальньому краю
        if t <= 0.0:
            continue
        half = HALF_WIDTH_AT_BASE * min(t, 1.0)
        for x in range(SIZE):
            u = abs(x + 0.5 - APEX_X) / half if half > 0 else 2.0   # 0 у центрі, 1 на боковому краю
            if u >= 1.0:
                continue
            a = CORE_ALPHA
            a *= 1.0 - smooth(SIDE_SOFT_FROM, 1.0, u)
            a *= 1.0 - smooth(FAR_SOFT_FROM, 1.0, t)
            a *= smooth(0.0, NEAR_SOFT_TO, t)
            px[x, y] = (255, 255, 255, int(round(a * 255)))
    img.save(OUT)
    print("saved", OUT)


if __name__ == "__main__":
    main()
