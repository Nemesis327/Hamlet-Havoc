# -*- coding: utf-8 -*-
"""
Génère les sprites de la forêt décorative qui entoure la carte (pixel art, style des unités :
contour sombre, 3 à 4 tons, lumière en haut à gauche).

Sorties (dans Assets/Sprites/Forest/, ou dans le dossier passé en argument) :
  ForestSheet.png  : planche unique (arbres animés, buissons, décors, mares, chemin, bêtes...)
  ForestSheet.json : rectangle et pivot de chaque sprite (lu par ForestSetupTool)
  ForestFloor.png  : sol de la forêt, raccordable (4x4 cases)

Échelle : 16 pixels « art » par case, agrandis x4 => 64 px par case (comme les bâtiments).
Usage : python Tools/ArtGen/forest.py [dossier]
"""
import json
import math
import os
import random
import sys

from PIL import Image

SCALE = 4
CELL = 16
OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Sprites", "Forest")

# ---------------------------------------------------------------- palette
OUTLINE = (20, 30, 26, 255)
PINE = [(28, 66, 52), (38, 90, 62), (54, 116, 72), (82, 146, 82), (130, 184, 100)]
ROUND = [(34, 66, 44), (50, 94, 52), (72, 124, 60), (104, 156, 70), (150, 190, 92)]
BIRCH_LEAF = [(60, 98, 46), (88, 132, 54), (122, 166, 66), (162, 196, 86), (204, 222, 120)]
BUSH = [(36, 74, 46), (54, 104, 56), (80, 136, 66), (122, 170, 82)]
TRUNK = [(48, 32, 26), (82, 56, 38), (116, 82, 54)]
BIRCH_BARK = [(150, 146, 136), (206, 202, 190), (236, 234, 224)]
STONE = [(62, 68, 70), (90, 98, 98), (122, 130, 124), (156, 162, 150)]
MOSS = (84, 130, 66)
FLOOR = [(38, 70, 46), (45, 82, 52), (53, 94, 58), (64, 108, 64)]
TUFT = [(52, 96, 56), (74, 124, 64), (104, 154, 76)]
LEAF = [(98, 76, 44), (124, 94, 52)]
MUSH = [(150, 44, 40), (200, 72, 56), (236, 222, 196)]
BROWN_MUSH = [(102, 70, 44), (142, 102, 62), (214, 196, 160)]
DIRT = [(104, 76, 50), (126, 94, 60), (148, 114, 74), (170, 136, 92)]
DIRT_EDGE = (72, 56, 38)
WATER = [(30, 70, 104), (42, 98, 138), (62, 132, 170), (120, 186, 214), (200, 236, 244)]
SAND = [(132, 112, 76), (168, 146, 100)]
LILY = [(46, 110, 58), (86, 150, 70)]
WOOD = [(70, 46, 30), (110, 76, 48), (150, 110, 70)]
FLOWERS = [
    [(196, 50, 52), (240, 96, 84)],      # coquelicot
    [(226, 176, 40), (252, 224, 96)],    # bouton d'or
    [(214, 214, 226), (252, 252, 252)],  # marguerite
    [(132, 76, 176), (180, 124, 220)],   # lavande
    [(64, 110, 200), (112, 162, 236)],   # myosotis
]

BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]


def dither(x, y, t):
    """Vrai si la case (x, y) passe au ton supérieur pour une fraction t (0..1)."""
    return t * 16 > BAYER[y % 4][x % 4] + 0.5


def band(x, y, tone, top):
    """Ton entier d'après une valeur continue ; tramage seulement près de la frontière."""
    t = math.floor(tone)
    frac = tone - t
    if 0.4 < frac < 0.6 and (x + y) % 2 == 0:
        t += 1
    elif frac >= 0.6:
        t += 1
    return int(max(0, min(top, t)))


def rgba(c, a=255):
    return (c[0], c[1], c[2], a)


class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.px = [[None] * w for _ in range(h)]

    def set(self, x, y, c):
        x, y = int(x), int(y)
        if 0 <= x < self.w and 0 <= y < self.h:
            self.px[y][x] = c if len(c) == 4 else rgba(c)

    def get(self, x, y):
        if 0 <= x < self.w and 0 <= y < self.h:
            return self.px[y][x]
        return None

    def outline(self, color=OUTLINE):
        """Contour d'un pixel autour de tout ce qui est opaque (4-voisins)."""
        add = []
        for y in range(self.h):
            for x in range(self.w):
                if self.px[y][x] is not None:
                    continue
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    c = self.get(x + dx, y + dy)
                    if c is not None and c[3] == 255 and c != color:
                        add.append((x, y))
                        break
        for x, y in add:
            self.px[y][x] = color

    def image(self):
        im = Image.new("RGBA", (self.w, self.h), (0, 0, 0, 0))
        for y in range(self.h):
            for x in range(self.w):
                if self.px[y][x] is not None:
                    im.putpixel((x, y), self.px[y][x])
        return im.resize((self.w * SCALE, self.h * SCALE), Image.NEAREST)


def blobs_fill(cv, blobs, palette, light=(0.55, 0.75, 0.6), base=1.2, gain=2.0, crevice=True, max_y=None):
    """Remplit des boules ombrées (feuillage, buissons). Renvoie la boule propriétaire de chaque pixel."""
    owner = {}
    top = len(palette) - 2
    for y in range(cv.h if max_y is None else max_y):
        for x in range(cv.w):
            best = None
            for idx, (bx, by_, r) in enumerate(blobs):
                d2 = ((x - bx) ** 2 + (y - by_) ** 2) / (r * r)
                if d2 <= 1:
                    nz = math.sqrt(1 - d2)
                    z = nz * 4.0 + by_ * 0.35          # grappes : la boule la plus basse passe devant
                    if best is None or z > best[0]:
                        best = (z, idx, (x - bx) / r, (y - by_) / r, nz)
            if best is None:
                continue
            _, idx, nx, ny, nz = best
            owner[(x, y)] = idx
            tone = base + (-nx * light[0] - ny * light[1] + nz * light[2]) * gain
            cv.set(x, y, palette[band(x, y, tone, top)])
    if crevice:
        for (x, y), idx in owner.items():
            up = owner.get((x, y - 1))
            left = owner.get((x - 1, y))
            if (up is not None and up != idx) or (left is not None and left != idx and (x + y) % 2 == 0):
                cv.set(x, y, palette[0])
    for bx, by_, r in blobs:                           # reflets
        hx, hy = int(bx - r * 0.45), int(by_ - r * 0.5)
        if owner.get((hx, hy)) is not None:
            cv.set(hx, hy, palette[-1])
            cv.set(hx + 1, hy, palette[-1])
    return owner


# ---------------------------------------------------------------- arbres
def trunk(cv, cx, base, width, height, palette=TRUNK, birch=False):
    for y in range(base - height, base + 1):
        for x in range(cx - width // 2, cx - width // 2 + width):
            rel = (x - (cx - width // 2)) / max(1, width - 1)
            tone = 2 if rel < 0.34 else (1 if rel < 0.75 else 0)
            cv.set(x, y, palette[tone])
            if birch and (y * 7 + x * 3) % 9 == 0:
                cv.set(x, y, (40, 36, 34))             # taches du bouleau
    cv.set(cx - width // 2 - 1, base, palette[1])
    cv.set(cx + width - width // 2, base, palette[0])


def pine(sway, seed, w, h, tiers):
    """Sapin à étages. sway : -1..1, décale les étages du haut (le vent)."""
    rnd = random.Random(seed)
    cv = Canvas(w, h)
    cx, base = w // 2, h - 2
    trunk(cv, cx, base, 3 if w < 26 else 4, max(4, h // 7))
    top = 2
    bottom = base - max(3, h // 9)
    span = (bottom - top) / tiers
    max_half = w / 2 - 2
    for i in range(tiers):
        frac = i / max(1, tiers - 1)
        dx = round(sway * (2.2 - 1.9 * frac) * (h / 50))
        t_top = int(top + i * span * 0.92)
        t_bot = int(top + (i + 1) * span + 3)
        half = max_half * (0.38 + 0.62 * frac) + rnd.uniform(-0.6, 0.6)
        for y in range(t_top, t_bot + 1):
            k = (y - t_top) / max(1, t_bot - t_top)
            hw = max(1.0, half * k + 1.2)
            for x in range(int(cx + dx - hw), int(cx + dx + hw) + 1):
                rel = (x - (cx + dx)) / hw
                if y == t_bot and ((x + i) % 3 == 0):
                    continue
                if y >= t_bot - 1:
                    t = 0
                else:
                    t = band(x, y, 2.35 - rel * 1.25 - k * 0.6, 3)
                cv.set(x, y, PINE[t])
        for y in range(t_top + 2, t_bot - 1, 3):
            k = (y - t_top) / max(1, t_bot - t_top)
            hw = max(1.0, half * k + 1.2)
            cv.set(int(cx + dx - hw + 1), y, PINE[4])
    cv.outline()
    return cv


def leafy(sway, seed, w, h, trunk_w, trunk_h, n, rmin, rmax, palette=ROUND, birch=False):
    """Feuillu en boules de feuillage, ombré par boule (lumière en haut à gauche)."""
    rnd = random.Random(seed)
    cv = Canvas(w, h)
    cx, base = w // 2, h - 2
    trunk(cv, cx, base, trunk_w, trunk_h, BIRCH_BARK if birch else TRUNK, birch)
    by = base - trunk_h + 3
    bark = BIRCH_BARK if birch else TRUNK
    for i in range(4):
        cv.set(cx - 2 - i, by - i, bark[1])
        cv.set(cx + 2 + i, by - 1 - i, bark[0])
    ctop = 3
    cbot = base - trunk_h + 2
    ccy = (ctop + cbot) / 2
    # Boules tirées dans l'ellipse du houppier : elles restent toutes collées au centre.
    ex = max(1.0, w / 2 - rmax - 1)
    ey = max(1.0, (cbot - ctop) / 2 - rmax * 0.8)
    blobs = []
    for _ in range(n):
        a = rnd.uniform(0, 2 * math.pi)
        d = math.sqrt(rnd.random())
        blobs.append([cx + math.cos(a) * ex * d, ccy + math.sin(a) * ey * d, rnd.uniform(rmin, rmax)])
    blobs.append([cx, ccy, min(ex, ey) * 0.7 + rmin * 0.6])
    for b in blobs:
        height = 1 - (b[1] - ctop) / max(1, cbot - ctop)
        b[0] += sway * (0.6 + 1.6 * height) * (h / 46)
    blobs_fill(cv, blobs, palette, max_y=cbot + 3)
    cv.outline()
    return cv


def bush(sway, seed, berries=False):
    rnd = random.Random(seed)
    cv = Canvas(20, 13)
    blobs = [[6 + rnd.uniform(-1, 1), 7, 4.6], [13 + rnd.uniform(-1, 1), 7, 4.4], [9.5, 5, 4.4]]
    for b in blobs:
        b[0] += sway * 0.8 * (1 if b[1] < 6 else 0.4)
    owner = blobs_fill(cv, blobs, BUSH, base=1.0, gain=1.6, crevice=False, max_y=12)
    if berries:
        for (x, y) in list(owner)[::7]:
            if rnd.random() < 0.5:
                cv.set(x, y, (200, 40, 60))
    cv.outline()
    return cv


# ---------------------------------------------------------------- petits décors
def rock(seed, w=13, h=9, mossy=0.45):
    rnd = random.Random(seed)
    cv = Canvas(w, h)
    for y in range(1, h - 1):
        for x in range(1, w - 1):
            nx = (x - w / 2) / (w / 2 - 1)
            ny = (y - h / 2 - 0.5) / (h / 2 - 1)
            if nx * nx + ny * ny * 1.1 > 1 + rnd.uniform(-0.08, 0.05):
                continue
            cv.set(x, y, STONE[band(x, y, 1.6 - nx * 0.9 - ny * 1.2, 3)])
            if ny < -0.3 and rnd.random() < mossy:
                cv.set(x, y, MOSS)
    cv.outline()
    return cv


def stump():
    w, h = 12, 9
    cv = Canvas(w, h)
    for y in range(3, h - 1):
        for x in range(2, w - 2):
            rel = (x - 2) / (w - 5)
            cv.set(x, y, TRUNK[2] if rel < 0.3 else (TRUNK[1] if rel < 0.75 else TRUNK[0]))
    for x in range(2, w - 2):
        cv.set(x, 2, (168, 132, 88))
        cv.set(x, 3, (140, 108, 70))
    cv.set(5, 2, (116, 84, 56))
    cv.set(6, 3, (116, 84, 56))
    cv.set(3, 4, MOSS)
    cv.set(4, 5, MOSS)
    cv.outline()
    return cv


def log(seed, length=30, mossy=True):
    """Tronc couché au sol, bout coupé à droite."""
    rnd = random.Random(seed)
    w, h = length, 11
    cv = Canvas(w, h)
    for x in range(2, w - 4):
        for y in range(2, h - 2):
            rel = (y - 2) / (h - 5)
            t = 2 if rel < 0.3 else (1 if rel < 0.75 else 0)
            cv.set(x, y, TRUNK[t])
            if t > 0 and (x * 5 + y * 3) % 11 == 0:
                cv.set(x, y, TRUNK[0])                  # écorce
            if mossy and rel < 0.3 and rnd.random() < 0.35:
                cv.set(x, y, MOSS)
    for y in range(2, h - 2):                          # bout coupé
        for x in range(w - 4, w - 1):
            cv.set(x, y, (176, 140, 94))
    cv.set(w - 3, h // 2, (128, 96, 62))
    cv.set(w - 2, h // 2 - 1, (128, 96, 62))
    cv.set(6, 1, TRUNK[1])                              # branche cassée
    cv.set(7, 0, TRUNK[1])
    cv.outline()
    return cv


def mushrooms(palette=MUSH):
    w, h = 9, 7
    cv = Canvas(w, h)
    for (mx, my, r) in ((2, 3, 2), (6, 2, 2)):
        for x in range(mx - r, mx + r + 1):
            cv.set(x, my, palette[1] if x < mx + 1 else palette[0])
        cv.set(mx - r + 1, my - 1, palette[1])
        cv.set(mx, my - 1, palette[1])
        cv.set(mx + r - 1, my - 1, palette[0])
        if palette is MUSH:
            cv.set(mx - 1, my, palette[2])
        for y in range(my + 1, h - 1):
            cv.set(mx, y, palette[2] if palette is MUSH else (220, 206, 176))
    cv.outline()
    return cv


def fern(seed):
    rnd = random.Random(seed)
    w, h = 14, 10
    cv = Canvas(w, h)
    cx, base = w // 2, h - 1
    for angle in (-70, -40, -12, 12, 40, 70):
        a = math.radians(angle + rnd.uniform(-6, 6))
        length = rnd.uniform(6, 8)
        for i in range(int(length)):
            x = cx + math.sin(a) * i
            y = base - math.cos(a) * i * 0.9 - (i * i) * 0.02 * (1 if abs(angle) > 30 else 0)
            cv.set(x, y, TUFT[1] if i < length * 0.6 else TUFT[2])
            if i % 2 == 1 and i < length - 1:
                cv.set(x + 1, y, TUFT[0])
    cv.outline()
    return cv


def tall_grass(seed):
    rnd = random.Random(seed)
    w, h = 10, 8
    cv = Canvas(w, h)
    for x in range(1, w - 1, 2):
        hgt = rnd.randint(4, 7)
        lean = rnd.choice((-1, 0, 1))
        for j in range(hgt):
            cv.set(x + (lean if j > hgt * 0.6 else 0), h - 1 - j, TUFT[min(2, j * 3 // hgt)])
    cv.outline()
    return cv


def flowers(palette, seed):
    rnd = random.Random(seed)
    w, h = 11, 7
    cv = Canvas(w, h)
    for _ in range(7):
        x, y = rnd.randint(1, w - 2), rnd.randint(2, h - 2)
        cv.set(x, y + 1, TUFT[1])
        cv.set(x, y, palette[1])
        cv.set(x + 1, y, palette[0])
        if rnd.random() < 0.5:
            cv.set(x, y - 1, palette[1])
    for _ in range(4):
        cv.set(rnd.randint(0, w - 1), h - 1, TUFT[2])
    return cv


def signpost():
    """Panneau de bois à l'entrée du village (sans texte : deux flèches)."""
    w, h = 18, 22
    cv = Canvas(w, h)
    for y in range(4, h - 1):
        cv.set(8, y, WOOD[1])
        cv.set(9, y, WOOD[0])
    for (y0, flip) in ((3, False), (9, True)):
        for y in range(y0, y0 + 5):
            for x in range(2, 16):
                tip = (x >= 13 and not flip) or (x <= 4 and flip)
                edge = abs(y - (y0 + 2))
                if tip and ((not flip and x - 13 > 2 - edge) or (flip and 4 - x > 2 - edge)):
                    continue
                cv.set(x, y, WOOD[2] if y == y0 else WOOD[1])
        for x in range(5, 13, 3):
            cv.set(x, y0 + 2, WOOD[0])
    cv.set(7, h - 1, TUFT[1])
    cv.set(10, h - 1, TUFT[2])
    cv.outline()
    return cv


def lantern(frame):
    """Poteau à lanterne ; frame 0/1 : la flamme vacille."""
    w, h = 10, 26
    cv = Canvas(w, h)
    for y in range(6, h - 1):
        cv.set(4, y, WOOD[1])
        cv.set(5, y, WOOD[0])
    for x in range(2, 8):                               # potence
        cv.set(x, 4, WOOD[1])
    for y in range(5, 11):                              # cage de la lanterne
        cv.set(2, y, (50, 46, 44))
        cv.set(7, y, (50, 46, 44))
    for x in range(2, 8):
        cv.set(x, 5, (50, 46, 44))
        cv.set(x, 11, (50, 46, 44))
    flame = [(252, 214, 110), (255, 246, 190)] if frame == 0 else [(240, 170, 70), (252, 214, 110)]
    for y in range(6, 11):
        for x in range(3, 7):
            cv.set(x, y, flame[0])
    cv.set(4, 7 + frame, flame[1])
    cv.set(5, 8, flame[1])
    cv.outline()
    return cv


def glow():
    """Halo doux (lanternes)."""
    w = h = 24
    cv = Canvas(w, h)
    for y in range(h):
        for x in range(w):
            d = math.hypot(x - w / 2 + 0.5, y - h / 2 + 0.5) / (w / 2)
            if d < 1:
                a = 70 if d < 0.4 else (40 if d < 0.7 else 18)
                cv.set(x, y, (255, 214, 120, a))
    return cv


def butterfly(color, frame):
    w, h = 7, 5
    cv = Canvas(w, h)
    cv.set(3, 1, (40, 30, 30))
    cv.set(3, 2, (40, 30, 30))
    cv.set(3, 3, (40, 30, 30))
    if frame == 0:                                      # ailes ouvertes
        for (x, y) in ((1, 0), (2, 1), (1, 1), (0, 1), (1, 2), (2, 2), (1, 3), (2, 3)):
            cv.set(x, y, color[1] if y < 2 else color[0])
            cv.set(6 - x, y, color[1] if y < 2 else color[0])
    else:                                               # ailes fermées
        for (x, y) in ((2, 0), (2, 1), (2, 2), (4, 0), (4, 1), (4, 2)):
            cv.set(x, y, color[1])
    return cv


# ---------------------------------------------------------------- eau
def pond(frame, seed, w, h):
    """Mare : rive de sable et de cailloux, eau ombrée, nénuphars, reflets qui bougent (3 images)."""
    rnd = random.Random(seed)
    cv = Canvas(w, h)
    cx, cy = w / 2, h / 2 + 1
    rx, ry = w / 2 - 1, h / 2 - 2
    wobble = [rnd.uniform(-0.06, 0.06) for _ in range(16)]

    def radius(x, y):
        a = math.atan2(y - cy, x - cx)
        k = int((a + math.pi) / (2 * math.pi) * 16) % 16
        return ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 - wobble[k]

    for y in range(h):
        for x in range(w):
            d = radius(x, y)
            if d > 1:
                continue
            if d > 0.78:
                cv.set(x, y, SAND[1] if y < cy else SAND[0])
            elif d > 0.66:
                cv.set(x, y, WATER[0])
            else:
                depth = 1 - d / 0.66
                cv.set(x, y, WATER[band(x, y, 1 + depth * 1.6 - (y - cy) / ry * 0.4, 2)])
    shift = (frame - 1) * 2
    for i in range(6):                                  # reflets
        sx = int(cx - rx * 0.5 + rnd.uniform(0, rx) + shift * (1 if i % 2 else -1))
        sy = int(cy - ry * 0.45 + rnd.uniform(0, ry * 0.9))
        if radius(sx, sy) < 0.5:
            for k in range(rnd.randint(2, 4)):
                if radius(sx + k, sy) < 0.55:
                    cv.set(sx + k, sy, WATER[3] if k else WATER[4])
    for _ in range(3):                                  # nénuphars
        lx = int(cx + rnd.uniform(-rx * 0.5, rx * 0.5))
        ly = int(cy + rnd.uniform(-ry * 0.3, ry * 0.4))
        for (dx, dy) in ((0, 0), (1, 0), (-1, 0), (0, 1), (1, 1), (-1, 1), (0, -1)):
            cv.set(lx + dx, ly + dy, LILY[1] if dy < 1 else LILY[0])
        cv.set(lx + 1, ly - 1, (236, 170, 196))
    for _ in range(7):                                  # cailloux de la rive
        a = rnd.uniform(0, 2 * math.pi)
        x, y = cx + math.cos(a) * rx * 0.95, cy + math.sin(a) * ry * 0.95
        cv.set(x, y, STONE[2])
        cv.set(x + 1, y, STONE[1])
    for i in range(5):                                  # roseaux sur le bord gauche
        x = int(cx - rx * 0.8) + i * 2
        top = int(cy - ry * 0.5) - rnd.randint(2, 5) - (frame == 1 and i % 2)
        for y in range(top, int(cy)):
            cv.set(x, y, TUFT[1])
        cv.set(x, top, (122, 84, 50))
        cv.set(x, top + 1, (122, 84, 50))
    cv.outline()
    return cv


# ---------------------------------------------------------------- chemin
def dirt_blob(seed, border):
    """Morceau de chemin de terre ; border=True : le liseré plus sombre posé dessous."""
    rnd = random.Random(seed)
    w, h = 28, 24
    cv = Canvas(w, h)
    blobs = [(w / 2 + rnd.uniform(-3, 3), h / 2 + rnd.uniform(-2, 2), rnd.uniform(7, 9)) for _ in range(4)]
    grow = 1.6 if border else 0
    for y in range(h):
        for x in range(w):
            inside = any(((x - bx) ** 2 + ((y - by_) * 1.15) ** 2) <= (r + grow) ** 2 for bx, by_, r in blobs)
            if not inside:
                continue
            if border:
                cv.set(x, y, DIRT_EDGE)
            else:
                v = rnd.random()
                cv.set(x, y, DIRT[2] if v < 0.55 else (DIRT[1] if v < 0.85 else DIRT[3]))
    if not border:
        for _ in range(6):                              # cailloux et traces
            x, y = rnd.randint(6, w - 7), rnd.randint(5, h - 6)
            if cv.get(x, y) is not None:
                cv.set(x, y, DIRT[0])
                if rnd.random() < 0.5 and cv.get(x + 1, y) is not None:
                    cv.set(x + 1, y, STONE[2])
    return cv


# ---------------------------------------------------------------- divers
def shadow():
    w, h = 26, 9
    cv = Canvas(w, h)
    for y in range(h):
        for x in range(w):
            nx = (x - w / 2 + 0.5) / (w / 2)
            ny = (y - h / 2 + 0.5) / (h / 2)
            d = nx * nx + ny * ny
            if d <= 1:
                cv.set(x, y, (10, 24, 14, 100 if d < 0.55 else 55))
    return cv


def firefly(frame):
    cv = Canvas(5, 5)
    g = 110 if frame == 0 else 60
    for x, y in ((2, 1), (1, 2), (3, 2), (2, 3)):
        cv.set(x, y, (180, 230, 110, g))
    cv.set(2, 2, (240, 255, 170, 255))
    return cv


def edge_gradient():
    """Bande verticale : transparente en haut, sombre en bas (assombrit le bord extérieur)."""
    w, h = 4, 32
    cv = Canvas(w, h)
    for y in range(h):
        t = y / (h - 1)
        for x in range(w):
            steps = 4
            level = math.floor(t * steps)
            if level < steps and dither(x, y, t * steps - level):
                level += 1
            a = int(min(1.0, level / steps) * 190)
            if a > 0:
                cv.set(x, y, (6, 14, 12, a))
    return cv


def floor_tile(seed=7):
    n = 4 * CELL
    rnd = random.Random(seed)
    cv = Canvas(n, n)
    g = 8
    grid = [[rnd.random() for _ in range(g)] for _ in range(g)]

    def noise(x, y):
        fx, fy = x / n * g, y / n * g
        x0, y0 = int(fx) % g, int(fy) % g
        x1, y1 = (x0 + 1) % g, (y0 + 1) % g
        tx, ty = fx - int(fx), fy - int(fy)
        tx, ty = tx * tx * (3 - 2 * tx), ty * ty * (3 - 2 * ty)
        a = grid[y0][x0] * (1 - tx) + grid[y0][x1] * tx
        b = grid[y1][x0] * (1 - tx) + grid[y1][x1] * tx
        return a * (1 - ty) + b * ty

    for y in range(n):
        for x in range(n):
            cv.set(x, y, FLOOR[band(x, y, noise(x, y) * 2.4, 2)])

    def wset(x, y, c):
        cv.set(x % n, y % n, c)

    for _ in range(34):
        x, y = rnd.randrange(n), rnd.randrange(n)
        for k, dx in enumerate((-1, 0, 1)):
            for j in range(2 + (k == 1)):
                wset(x + dx, y - j, TUFT[min(2, j)] if dx <= 0 else TUFT[0])
    for _ in range(14):
        x, y = rnd.randrange(n), rnd.randrange(n)
        c = LEAF[rnd.randrange(2)]
        wset(x, y, c)
        wset(x + 1, y, c)
    for _ in range(8):
        x, y = rnd.randrange(n), rnd.randrange(n)
        wset(x, y, STONE[2])
        wset(x + 1, y, STONE[1])
        wset(x, y + 1, STONE[0])
        wset(x + 1, y + 1, STONE[0])
    for _ in range(10):                                 # petites fleurs isolées
        x, y = rnd.randrange(n), rnd.randrange(n)
        wset(x, y, FLOWERS[rnd.randrange(len(FLOWERS))][1])
    for _ in range(16):
        x, y = rnd.randrange(n), rnd.randrange(n)
        wset(x, y, FLOOR[3])
    return cv


# ---------------------------------------------------------------- planche
def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    sprites = []        # (nom, Canvas, pivot en pixels art depuis le bas-gauche)
    frames = [-1.0, -0.35, 0.35, 1.0]

    # Arbres : de petit à grand (le plus grand est le plus rare, réglé par ForestSetupTool).
    trees = [
        ("pineS", lambda s: pine(s, 101, 22, 34, 3)),
        ("pineM", lambda s: pine(s, 102, 32, 50, 5)),
        ("pineL", lambda s: pine(s, 103, 42, 66, 6)),
        ("oakS", lambda s: leafy(s, 201, 28, 34, 3, 9, 5, 4.0, 5.5)),
        ("oakM", lambda s: leafy(s, 202, 38, 46, 5, 13, 8, 5.0, 7.0)),
        ("oakL", lambda s: leafy(s, 203, 50, 58, 6, 16, 11, 6.0, 8.5)),
        ("birch", lambda s: leafy(s, 204, 28, 46, 3, 16, 8, 4.5, 6.0, BIRCH_LEAF, True)),
    ]
    for name, make in trees:
        for f, s in enumerate(frames):
            cv = make(s)
            sprites.append((f"{name}_{f}", cv, (cv.w / 2, 2)))
    for name, seed, berries in (("bush0", 300, False), ("bush1", 301, False), ("bush2", 302, True)):
        for f, s in enumerate(frames):
            cv = bush(s, seed, berries)
            sprites.append((f"{name}_{f}", cv, (cv.w / 2, 1)))

    # Décors debout (triés avec les arbres) et décors au sol.
    standing = [("fern0", fern(500)), ("fern1", fern(501)), ("grass0", tall_grass(510)), ("grass1", tall_grass(511)),
                ("mushRed", mushrooms(MUSH)), ("mushBrown", mushrooms(BROWN_MUSH)), ("stump", stump()),
                ("boulder", rock(420, 18, 13, 0.6))]
    for name, cv in standing:
        sprites.append((name, cv, (cv.w / 2, 1)))
    ground = [("rock0", rock(400)), ("rock1", rock(401)), ("rock2", rock(402)),
              ("log0", log(600, 30)), ("log1", log(601, 22, False))]
    for i, pal in enumerate(FLOWERS):
        ground.append((f"flowers{i}", flowers(pal, 700 + i)))
    for name, cv in ground:
        sprites.append((name, cv, (cv.w / 2, 1)))

    for f in range(3):
        cv = pond(f, 800, 76, 46)
        sprites.append((f"pond0_{f}", cv, (cv.w / 2, cv.h / 2)))
        cv = pond(f, 801, 56, 36)
        sprites.append((f"pond1_{f}", cv, (cv.w / 2, cv.h / 2)))
    for i in range(3):
        cv = dirt_blob(900 + i, False)
        sprites.append((f"path{i}", cv, (cv.w / 2, cv.h / 2)))
        cv = dirt_blob(900 + i, True)
        sprites.append((f"pathEdge{i}", cv, (cv.w / 2, cv.h / 2)))

    cv = signpost()
    sprites.append(("signpost", cv, (cv.w / 2, 1)))
    for f in range(2):
        cv = lantern(f)
        sprites.append((f"lantern_{f}", cv, (cv.w / 2, 1)))
    cv = glow()
    sprites.append(("glow", cv, (cv.w / 2, cv.h / 2)))
    for i, color in enumerate(([(214, 214, 226), (252, 252, 252)], [(226, 176, 40), (252, 224, 96)],
                               [(64, 110, 200), (112, 162, 236)])):
        for f in range(2):
            cv = butterfly(color, f)
            sprites.append((f"butterfly{i}_{f}", cv, (cv.w / 2, cv.h / 2)))
    cv = shadow()
    sprites.append(("shadow", cv, (cv.w / 2, cv.h / 2)))
    for f in range(2):
        cv = firefly(f)
        sprites.append((f"firefly_{f}", cv, (cv.w / 2, cv.h / 2)))
    cv = edge_gradient()
    sprites.append(("edge", cv, (cv.w / 2, 0)))

    # Rangement en étagères (du plus haut au plus bas), 2 px art de marge.
    pad = 2
    sheet_w = 400
    order = sorted(sprites, key=lambda s: -s[1].h)
    x = y = pad
    row_h = 0
    placed = []
    for name, cv, pivot in order:
        if x + cv.w + pad > sheet_w:
            x = pad
            y += row_h + pad
            row_h = 0
        placed.append((name, cv, pivot, x, y))
        x += cv.w + pad
        row_h = max(row_h, cv.h)
    sheet_h = y + row_h + pad
    sheet = Image.new("RGBA", (sheet_w * SCALE, sheet_h * SCALE), (0, 0, 0, 0))
    meta = {"pixelsPerUnit": CELL * SCALE, "width": sheet_w * SCALE, "height": sheet_h * SCALE, "sprites": []}
    for name, cv, pivot, px, py in placed:
        sheet.paste(cv.image(), (px * SCALE, py * SCALE))
        meta["sprites"].append({
            "name": name,
            # rectangle en pixels de texture, origine en bas à gauche (convention Unity)
            "x": px * SCALE, "y": (sheet_h - py - cv.h) * SCALE,
            "w": cv.w * SCALE, "h": cv.h * SCALE,
            "pivotX": pivot[0] / cv.w, "pivotY": pivot[1] / cv.h,
        })
    sheet.save(os.path.join(OUT_DIR, "ForestSheet.png"))
    with open(os.path.join(OUT_DIR, "ForestSheet.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=1)
    floor_tile().image().save(os.path.join(OUT_DIR, "ForestFloor.png"))
    print(f"{len(placed)} sprites, planche {sheet_w * SCALE}x{sheet_h * SCALE}")


if __name__ == "__main__":
    main()
