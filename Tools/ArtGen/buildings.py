# -*- coding: utf-8 -*-
"""
Génère les sprites des bâtiments dans le style des unités : 64 pixels par case (la densité des unités),
contour noir, traits noirs entre les pièces, volumes ombrés sur 5 à 7 tons, lumière en haut à gauche.
Chaque pièce est dessinée sur son propre calque puis posée avec son contour (stamp).

Sorties : Assets/Sprites/Buildings/<Nom>.png (ou le dossier passé en argument), 64 px par case.
  Maison 4x4, Banque 3x3, Ferme 2x2, Canon / Bombe / Rempart 1x1, Mortier (mystique) 2x2, Arène (colisée) 3x3,
  bâtiments de troupe : Chapiteau 3x3, Laboratoire 2x2, Atelier 2x2, Dojo 3x3, Chapelle 2x2,
  Tuyau_ia (tuyau du Plombier, 192x128 agrandi x8 : même taille de fichier que l'ancien).
Usage : python Tools/ArtGen/buildings.py [dossier] [Nom ...]
"""
import math
import os
import random
import sys

from pixelart import Canvas

CELL = 64
OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Sprites", "Buildings")

# ---------------------------------------------------------------- palettes (du plus sombre au plus clair)
BLACK = (0, 0, 0, 255)
STONE = [(46, 48, 62), (70, 74, 90), (100, 104, 122), (134, 138, 156), (172, 176, 192), (210, 214, 226)]
WOOD = [(48, 26, 14), (78, 44, 24), (110, 66, 36), (146, 94, 52), (186, 132, 78), (222, 172, 112)]
BLUE = [(18, 28, 78), (30, 48, 128), (44, 74, 180), (66, 106, 220), (106, 150, 244), (164, 196, 255)]
RED = [(78, 16, 20), (128, 28, 32), (176, 42, 42), (216, 70, 58), (244, 112, 92), (255, 168, 146)]
GOLD = [(120, 72, 14), (176, 116, 22), (226, 164, 36), (250, 206, 70), (255, 236, 140)]
MARBLE = [(118, 118, 138), (160, 160, 178), (198, 198, 212), (226, 226, 236), (246, 246, 252)]
CREAM = [(132, 104, 70), (176, 144, 98), (212, 184, 132), (236, 214, 166), (250, 236, 198)]
GLASS = [(20, 32, 66), (36, 64, 116), (62, 110, 170), (120, 176, 226), (210, 236, 255)]
GREEN = [(22, 52, 30), (36, 84, 42), (54, 120, 54), (84, 160, 70), (140, 204, 100)]
PURPLE = [(34, 24, 50), (54, 40, 76), (78, 60, 104), (106, 86, 136), (140, 120, 170)]
COPPER = [(70, 32, 16), (116, 56, 28), (164, 86, 42), (208, 120, 62), (238, 166, 104), (255, 212, 160)]
IRON = [(14, 14, 20), (32, 34, 44), (52, 56, 70), (78, 84, 102), (112, 120, 140), (160, 168, 188), (214, 220, 234)]
SLATE = [(24, 28, 42), (38, 44, 64), (56, 64, 90), (78, 88, 118), (106, 118, 150), (140, 152, 184)]
BRICK = [(80, 30, 22), (118, 46, 32), (156, 68, 46), (190, 98, 68), (220, 136, 102)]
HAY = [(126, 86, 22), (176, 128, 36), (216, 170, 60), (240, 206, 96), (255, 236, 156)]
DIRT = [(62, 42, 26), (90, 62, 38), (120, 86, 56), (150, 112, 76)]
TOXIC = [(30, 96, 40), (60, 160, 64), (120, 220, 100), (200, 255, 170)]
PAPER = [(170, 160, 140), (210, 202, 182), (236, 230, 212), (252, 248, 236)]


def pick(pal, tone):
    return pal[max(0, min(len(pal) - 1, int(round(tone))))]


# ---------------------------------------------------------------- calques
def layer(w, h):
    return Canvas(w, h)


def stamp(dst, src, outline=True):
    """Pose un calque sur l'image, entouré d'un trait noir (comme les pièces des unités)."""
    if outline:
        src.outline(BLACK)
    for y in range(src.h):
        row = src.px[y]
        for x in range(src.w):
            if row[x] is not None:
                dst.px[y][x] = row[x]


def finish(cv, shadow_box=None):
    """Contour extérieur épaissi, puis ombre portée au sol (semi-transparente)."""
    cv.outline(BLACK)
    if shadow_box:
        cx, cy, rx, ry = shadow_box
        for y in range(int(cy - ry), int(cy + ry) + 1):
            for x in range(int(cx - rx), int(cx + rx) + 1):
                nx, ny = (x - cx) / rx, (y - cy) / ry
                if nx * nx + ny * ny <= 1 and cv.get(x, y) is None:
                    cv.set(x, y, (8, 22, 8, 70))
    return cv


# ---------------------------------------------------------------- matières
def gradient(pal, base, gx=-1.4, gy=-0.9, box=None):
    """Couleur d'une surface plane éclairée en haut à gauche (base : ton au centre)."""
    x0, y0, x1, y1 = box

    def color(x, y):
        rx = (x - x0) / max(1, x1 - x0) - 0.5
        ry = (y - y0) / max(1, y1 - y0) - 0.5
        return pick(pal, base + gx * rx + gy * ry)
    return color


def fill_poly(cv, points, pal, base, gx=-1.4, gy=-0.9):
    xs, ys = [p[0] for p in points], [p[1] for p in points]
    cv.polygon(points, gradient(pal, base, gx, gy, (min(xs), min(ys), max(xs), max(ys))))


def blocks(cv, x0, y0, x1, y1, pal, bw=16, bh=9, seed=1, base=2.6, mask=None, cracks=True):
    """Appareil de pierres (ou briques) en quinconce : joint sombre, arête claire en haut à gauche,
    arête sombre en bas à droite, ton propre à chaque pierre, quelques fissures."""
    rnd = random.Random(seed)
    tones = {}
    for y in range(y0, y1 + 1):
        row = (y - y0) // bh
        yy = (y - y0) % bh
        off = (row % 2) * (bw // 2) + (rnd.randint(0, 2) if False else 0)
        for x in range(x0, x1 + 1):
            if mask and not mask(x, y):
                continue
            xx = (x - x0 + off) % bw
            key = (row, (x - x0 + off) // bw)
            if key not in tones:
                tones[key] = base + rnd.uniform(-0.6, 0.6)
            light = -0.5 * ((x - x0) / max(1, x1 - x0) - 0.5)
            t = tones[key] + light
            if yy == bh - 1 or xx == bw - 1:
                c = pick(pal, 0)
            elif yy == 0 or xx == 0:
                c = pick(pal, t + 1.2)
            elif yy == bh - 2 or xx == bw - 2:
                c = pick(pal, t - 0.9)
            else:
                c = pick(pal, t)
            cv.set(x, y, c)
    if cracks:
        for _ in range(max(1, (x1 - x0) * (y1 - y0) // 1800)):
            x, y = rnd.randint(x0 + 3, x1 - 3), rnd.randint(y0 + 2, y1 - 2)
            for _ in range(rnd.randint(3, 6)):
                if not mask or mask(x, y):
                    cv.set(x, y, pick(pal, 0))
                x += rnd.choice((-1, 0, 1))
                y += 1


def planks(cv, x0, y0, x1, y1, pal, w=8, vertical=True, seed=2, base=2.6, nails=True):
    """Planches avec veinures, joints sombres et clous."""
    rnd = random.Random(seed)
    grains = {}
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            k = (x - x0) if vertical else (y - y0)
            along = (y - y0) if vertical else (x - x0)
            board = k // w
            kk = k % w
            if board not in grains:
                grains[board] = (base + rnd.uniform(-0.5, 0.5), rnd.random() * 10)
            tone, phase = grains[board]
            light = -0.6 * (((x - x0) / max(1, x1 - x0)) - 0.5)
            if kk == w - 1:
                c = pick(pal, 0)
            elif kk == 0:
                c = pick(pal, tone + 1.1 + light)
            else:
                g = math.sin(along * 0.35 + phase + kk * 0.9)
                c = pick(pal, tone + light - (0.9 if g > 0.86 else 0))
            cv.set(x, y, c)
    if nails:
        for board in range(((x1 - x0) if vertical else (y1 - y0)) // w + 1):
            for end in (0, 1):
                if vertical:
                    x = x0 + board * w + w // 2
                    y = y0 + 3 if end == 0 else y1 - 3
                else:
                    y = y0 + board * w + w // 2
                    x = x0 + 3 if end == 0 else x1 - 3
                if x0 <= x <= x1 and y0 <= y <= y1:
                    cv.set(x, y, IRON[1])
                    cv.set(x - 1, y - 1, IRON[4])


def tile_roof(cv, points, pal, top, tile_w=12, tile_h=9, seed=3):
    """Toit de tuiles arrondies : rangées décalées, chaque tuile ombrée en dôme, bord bas sombre."""
    rnd = random.Random(seed)
    xs = [p[0] for p in points]
    left, right = min(xs), max(xs)
    tones = {}

    def color(x, y):
        r = (y - top) // tile_h
        yy = (y - top) % tile_h
        off = (r % 2) * (tile_w // 2)
        col = (x - left + off) // tile_w
        xx = (x - left + off) % tile_w
        key = (r, col)
        if key not in tones:
            tones[key] = 2.8 + rnd.uniform(-0.45, 0.45)
        light = -1.0 * ((x - left) / max(1, right - left) - 0.5)
        # Bas de la tuile arrondi : coins sombres.
        u = (xx - tile_w / 2 + 0.5) / (tile_w / 2)
        bottom = tile_h - 1 - int(2.2 * u * u)
        if yy >= bottom:
            return pick(pal, 0)
        dome = -u * 0.9 + (0.8 if yy <= 1 else 0) - (yy / tile_h) * 0.6
        return pick(pal, tones[key] + light + dome)

    cv.polygon(points, color)


def shingles(cv, points, pal, top, w=10, h=7, seed=4):
    """Bardeaux de bois rectangulaires."""
    rnd = random.Random(seed)
    xs = [p[0] for p in points]
    left, right = min(xs), max(xs)
    tones = {}

    def color(x, y):
        r = (y - top) // h
        yy = (y - top) % h
        off = (r % 2) * (w // 2)
        col = (x - left + off) // w
        xx = (x - left + off) % w
        key = (r, col)
        if key not in tones:
            tones[key] = 2.6 + rnd.uniform(-0.6, 0.6)
        light = -0.9 * ((x - left) / max(1, right - left) - 0.5)
        if yy == h - 1 or xx == w - 1:
            return pick(pal, 0)
        return pick(pal, tones[key] + light + (1 if yy == 0 else 0) - (0.7 if yy >= h - 2 else 0))

    cv.polygon(points, color)


def cylinder(cv, a, b, r0, r1, pal, rings=(), bright=3.2):
    """Cylindre de a à b (rayons r0 -> r1), ombré selon la distance à l'axe."""
    ax, ay = a
    bx, by = b
    L = math.hypot(bx - ax, by - ay)
    ux, uy = (bx - ax) / L, (by - ay) / L
    nx, ny = uy, -ux
    if ny > 0 or (ny == 0 and nx > 0):
        nx, ny = -nx, -ny
    x_lo, x_hi = int(min(ax, bx) - max(r0, r1) - 1), int(max(ax, bx) + max(r0, r1) + 2)
    y_lo, y_hi = int(min(ay, by) - max(r0, r1) - 1), int(max(ay, by) + max(r0, r1) + 2)
    for y in range(max(0, y_lo), min(cv.h, y_hi)):
        for x in range(max(0, x_lo), min(cv.w, x_hi)):
            px, py = x + 0.5 - ax, y + 0.5 - ay
            t = px * ux + py * uy
            if t < 0 or t > L:
                continue
            r = r0 + (r1 - r0) * t / L
            d = px * nx + py * ny
            if abs(d) > r:
                continue
            k = d / r
            tone = bright + k * 2.4 - (1.2 if k > 0.88 else 0) + (1.1 if 0.4 < k < 0.68 else 0)
            for (rt, rw) in rings:
                if abs(t - rt * L) < rw:
                    tone += 1 if abs(t - rt * L) < rw / 2 else -2
            cv.set(x, y, pick(pal, tone))


def sphere(cv, cx, cy, rx, ry, pal, base=None, spec=True):
    top = len(pal) - 1
    base = top * 0.45 if base is None else base

    def shade(nx, ny):
        nz = math.sqrt(max(0.0, 1 - nx * nx - ny * ny))
        light = -nx * 0.55 - ny * 0.65 + nz * 0.55
        t = base + light * top * 0.55
        if spec and -0.55 < nx < -0.25 and -0.6 < ny < -0.3:
            t = top
        return pick(pal, t)
    cv.ellipse(cx, cy, rx, ry, None, shade)


def column(cv, x0, y0, x1, y1, pal, flutes=True):
    """Colonne verticale ombrée en cylindre, cannelures."""
    w = x1 - x0
    for x in range(x0, x1 + 1):
        k = (x - x0) / max(1, w) * 2 - 1                 # -1 gauche .. 1 droite
        tone = len(pal) * 0.55 - k * 1.8 + (1 if -0.7 < k < -0.35 else 0)
        for y in range(y0, y1 + 1):
            c = pick(pal, tone)
            if flutes and (x - x0) % 4 == 3 and 0 < x - x0 < w:
                c = pick(pal, tone - 1.2)
            cv.set(x, y, c)


def window(cv, x, y, w, h, frame=WOOD, glass=GLASS, cross=True, arch=False, lit=None):
    """Fenêtre : cadre biseauté, vitre en dégradé avec reflet diagonal, croisillons, appui."""
    def inside_arch(px, py):
        if not arch:
            return True
        r = w / 2
        cy = y + r
        return py >= cy or (px - (x + r - 0.5)) ** 2 + (py - cy) ** 2 <= r * r

    for py in range(y, y + h):
        for px in range(x, x + w):
            if not inside_arch(px, py):
                continue
            edge = px in (x, x + w - 1) or py in (y, y + h - 1) or not inside_arch(px, py - 1)
            border = px in (x + 1, x + w - 2) or py in (y + 1, y + h - 2) or not inside_arch(px, py - 2)
            if edge or border:
                cv.set(px, py, pick(frame, 3.2 if (px < x + 2 or py < y + 2) else 1.8))
            else:
                if lit:
                    t = 1.4 + 1.6 * (1 - (py - y) / h)
                    cv.set(px, py, pick(lit, t))
                else:
                    t = 1.2 + 1.8 * (py - y) / h
                    d = (px - x) + (py - y)
                    if (w * 0.35) < d < (w * 0.55) or (w * 0.7) < d < (w * 0.78):
                        t = 3.8
                    cv.set(px, py, pick(glass, t))
    if cross and not lit:
        for py in range(y + 2, y + h - 2):
            if inside_arch(x + w // 2, py):
                cv.set(x + w // 2, py, pick(frame, 2.4))
                cv.set(x + w // 2 - 1, py, pick(frame, 3.4))
        for px in range(x + 2, x + w - 2):
            cv.set(px, y + h // 2, pick(frame, 2.4))
            cv.set(px, y + h // 2 - 1, pick(frame, 3.4))
    cv.fill(x - 2, y + h, x + w + 1, y + h + 2, pick(STONE, 3))
    cv.hline(x - 2, x + w + 1, y + h, pick(STONE, 5))


def door(cv, x, y, w, h, pal=WOOD, arch=True, hinge=IRON, handle=GOLD):
    """Porte de planches, arc en plein cintre, pentures de fer, anneau doré."""
    planks(cv, x, y, x + w - 1, y + h - 1, pal, w=max(5, w // 4), nails=False)
    if arch:
        r = w / 2
        for py in range(y, int(y + r)):
            for px in range(x, x + w):
                if (px - (x + r - 0.5)) ** 2 + (py - (y + r)) ** 2 > r * r:
                    cv.px[py][px] = None
    for hy in (y + h // 4 + (w // 4 if arch else 0), y + h * 3 // 4):
        cv.fill(x + 1, hy, x + w * 2 // 3, hy + 2, hinge[2])
        cv.hline(x + 1, x + w * 2 // 3, hy, hinge[4])
    hx, hy = x + w - 5, y + h * 5 // 9
    cv.ellipse(hx, hy, 2.2, 2.2, handle[3])
    cv.set(hx, hy, handle[0])


def soft_noise(cv, x0, y0, x1, y1, pal, base, seed=5, density=0.05, mask=None):
    """Enduit : ton de base en dégradé avec quelques taches."""
    rnd = random.Random(seed)
    grad = gradient(pal, base, -1.0, -0.7, (x0, y0, x1, y1))
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            if mask and not mask(x, y):
                continue
            c = grad(x, y)
            if rnd.random() < density:
                c = pick(pal, base - 0.8)
            cv.set(x, y, c)


# ---------------------------------------------------------------- bâtiments
def maison():
    W = H = 4 * CELL
    cv = Canvas(W, H)
    # Cheminée.
    L = layer(W, H)
    blocks(L, 178, 22, 206, 80, BRICK, bw=10, bh=6, seed=3)
    L.fill(172, 12, 212, 24, pick(STONE, 3))
    L.hline(172, 212, 12, pick(STONE, 5))
    L.fill(180, 8, 204, 12, pick(STONE, 1))
    stamp(cv, L)
    # Drapeau sur son mât.
    L = layer(W, H)
    cylinder(L, (62, 4), (62, 64), 2.5, 2.5, WOOD)
    sphere(L, 62, 4, 4, 4, GOLD)
    flag = [(64, 8), (84, 4), (104, 10), (120, 8), (114, 22), (118, 36), (98, 34), (82, 40), (64, 36)]
    L.polygon(flag, lambda x, y: pick(RED, 3.2 + 0.8 * math.sin(x * 0.15) - (y - 8) * 0.03))
    sphere(L, 90, 21, 6, 6, GOLD, spec=False)
    for i in range(8):                                   # rayons du soleil brodé
        a = i * math.pi / 4
        L.set(90 + math.cos(a) * 9, 21 + math.sin(a) * 9, GOLD[3])
    stamp(cv, L)
    # Toit de tuiles bleues.
    L = layer(W, H)
    tile_roof(L, [(2, 142), (254, 142), (214, 46), (42, 46)], BLUE, top=46)
    L.fill(40, 40, 216, 47, pick(BLUE, 4))
    L.hline(40, 216, 40, pick(BLUE, 5))
    stamp(cv, L)
    L = layer(W, H)
    L.fill(0, 138, 255, 143, GOLD[2])
    L.hline(0, 255, 138, GOLD[4])
    L.fill(2, 144, 253, 149, pick(WOOD, 1))
    stamp(cv, L)
    # Lucarne.
    L = layer(W, H)
    tile_roof(L, [(92, 114), (164, 114), (128, 58)], BLUE, top=58, tile_w=10, tile_h=8, seed=9)
    stamp(cv, L)
    L = layer(W, H)
    L.polygon([(104, 114), (152, 114), (152, 96), (128, 76), (104, 96)], gradient(CREAM, 3, box=(104, 76, 152, 114)))
    window(L, 114, 88, 28, 22, arch=True)
    stamp(cv, L)
    # Murs à colombages.
    L = layer(W, H)
    soft_noise(L, 18, 150, 237, 216, CREAM, 3.0)
    stamp(cv, L)
    L = layer(W, H)
    for x0 in (18, 86, 162, 228):
        planks(L, x0, 150, x0 + 9, 216, WOOD, w=10, nails=False, base=2.2)
    for y0 in (150, 180):
        planks(L, 18, y0, 237, y0 + 6, WOOD, w=7, vertical=False, nails=False, base=2.0)
    for (xa, xb) in ((28, 85), (96, 161), (172, 227)):
        for i in range(xb - xa):
            y = 187 + i * 28 // max(1, xb - xa)
            for t in range(4):
                L.set(xa + i, y + t - 1, pick(WOOD, 2 if t else 3))
    stamp(cv, L)
    # Fenêtres et volets bleus.
    for wx in (36, 178):
        L = layer(W, H)
        window(L, wx, 154, 40, 22)
        stamp(cv, L)
        for sx in (wx - 13, wx + 41):
            L = layer(W, H)
            planks(L, sx, 152, sx + 10, 177, BLUE, w=4, nails=False, base=3.0)
            stamp(cv, L)
        L = layer(W, H)                                  # jardinière fleurie
        planks(L, wx - 2, 180, wx + 41, 186, WOOD, w=6, vertical=False, nails=False)
        for i in range(10):
            x = wx + 2 + i * 4
            L.ellipse(x, 179, 2.2, 2, RED[3] if i % 2 else GOLD[3])
            L.set(x, 179, RED[5] if i % 2 else GOLD[4])
        stamp(cv, L)
    # Encadrement de pierre et porte.
    L = layer(W, H)
    arch_mask = lambda x, y: y >= 186 or (x - 127.5) ** 2 + (y - 186) ** 2 <= 30 * 30
    blocks(L, 98, 156, 157, 252, STONE, bw=14, bh=10, seed=11, base=3.4, mask=arch_mask, cracks=False)
    stamp(cv, L)
    L = layer(W, H)
    door(L, 108, 166, 40, 86)
    stamp(cv, L)
    # Lanterne murale.
    L = layer(W, H)
    L.fill(164, 186, 166, 192, IRON[2])
    L.fill(166, 190, 176, 206, IRON[1])
    L.fill(168, 193, 174, 204, GOLD[3])
    L.fill(169, 195, 171, 200, GOLD[4])
    stamp(cv, L)
    # Soubassement de pierre et marche.
    L = layer(W, H)
    blocks(L, 10, 216, 245, 250, STONE, bw=22, bh=11, seed=5, mask=lambda x, y: not (104 <= x <= 151))
    stamp(cv, L)
    L = layer(W, H)
    L.fill(96, 246, 160, 253, pick(STONE, 3))
    L.hline(96, 160, 246, pick(STONE, 5))
    stamp(cv, L)
    return finish(cv, (128, 251, 124, 5))


def banque():
    W = H = 3 * CELL
    cv = Canvas(W, H)
    # Fronton et pièce d'or.
    L = layer(W, H)
    fill_poly(L, [(6, 74), (186, 74), (96, 14)], MARBLE, 3.0)
    stamp(cv, L)
    L = layer(W, H)
    fill_poly(L, [(26, 68), (166, 68), (96, 26)], MARBLE, 1.6, gx=-0.8, gy=-0.4)
    stamp(cv, L)
    L = layer(W, H)
    sphere(L, 96, 50, 14, 14, GOLD, spec=True)
    L.ellipse(96, 50, 9, 9, None, lambda nx, ny: GOLD[1] if nx + ny > 0.3 else GOLD[3])
    for (dx, dy) in ((-4, -2), (0, -5), (4, -2)):        # couronne frappée
        L.fill(96 + dx - 1, 50 + dy - 2, 96 + dx + 1, 50 + dy + 3, GOLD[0])
    L.hline(91, 101, 52, GOLD[0])
    stamp(cv, L)
    # Corniche dorée et architrave.
    L = layer(W, H)
    L.fill(2, 74, 189, 81, GOLD[2])
    L.hline(2, 189, 74, GOLD[4])
    L.hline(2, 189, 81, GOLD[0])
    stamp(cv, L)
    L = layer(W, H)
    L.fill(8, 82, 183, 88, MARBLE[2])
    L.hline(8, 183, 82, MARBLE[4])
    stamp(cv, L)
    # Mur du fond sombre et porte de bronze.
    L = layer(W, H)
    L.fill(14, 89, 177, 158, (36, 32, 48))
    for y in range(92, 158, 9):
        L.hline(14, 177, y, (46, 42, 60))
    stamp(cv, L, outline=False)
    L = layer(W, H)
    door(L, 80, 104, 32, 54, pal=[(76, 48, 14), (110, 72, 22), (150, 102, 30), (190, 138, 46), (226, 176, 70), (250, 214, 110)],
         hinge=GOLD, handle=MARBLE)
    stamp(cv, L)
    # Colonnes cannelées.
    for cx in (18, 50, 126, 158):
        L = layer(W, H)
        column(L, cx, 96, cx + 15, 156, MARBLE)
        L.fill(cx - 4, 88, cx + 19, 95, MARBLE[3])
        L.hline(cx - 4, cx + 19, 88, MARBLE[4])
        L.fill(cx - 3, 156, cx + 18, 160, MARBLE[2])
        stamp(cv, L)
    # Marches.
    for i, (y, inset) in enumerate(((160, 6), (168, 2), (176, -2))):
        L = layer(W, H)
        L.fill(inset, y, W - 1 - inset, y + 7, MARBLE[3 - i % 2])
        L.hline(inset, W - 1 - inset, y, MARBLE[4])
        L.hline(inset, W - 1 - inset, y + 7, MARBLE[1])
        stamp(cv, L)
    # Piles de pièces et lingots.
    for (x, n) in ((6, 4), (16, 2), (176, 4), (186, 2)):
        L = layer(W, H)
        for k in range(n):
            y = 178 - k * 5
            L.ellipse(x, y, 6, 2.5, None, lambda nx, ny: GOLD[3] if ny < -0.2 else GOLD[2])
            L.hline(x - 6, x + 6, y + 2, GOLD[1])
        stamp(cv, L)
    return finish(cv, (96, 186, 92, 4))


def ferme():
    W = H = 2 * CELL
    cv = Canvas(W, H)
    # Toit à la Mansart en bardeaux.
    L = layer(W, H)
    shingles(L, [(2, 62), (126, 62), (108, 32), (64, 10), (20, 32)], WOOD, top=10)
    stamp(cv, L)
    L = layer(W, H)
    L.fill(0, 60, 127, 64, RED[0])
    L.hline(0, 127, 60, RED[2])
    stamp(cv, L)
    # Grange rouge.
    L = layer(W, H)
    planks(L, 10, 64, 117, 122, RED, w=7, base=3.0)
    stamp(cv, L)
    L = layer(W, H)
    for x0 in (10, 112):
        L.fill(x0, 64, x0 + 5, 122, MARBLE[3])
        L.vline(x0, 64, 122, MARBLE[4])
    stamp(cv, L)
    # Grenier à foin.
    L = layer(W, H)
    L.fill(50, 30, 77, 54, MARBLE[3])
    L.fill(54, 34, 73, 54, (40, 26, 20))
    for i in range(8):
        L.vline(55 + i * 2, 44 + (i % 3), 54, HAY[3 if i % 2 else 2])
    stamp(cv, L)
    # Grande porte blanche en X.
    L = layer(W, H)
    planks(L, 36, 78, 91, 122, RED, w=6, base=2.2, nails=False)
    stamp(cv, L)
    L = layer(W, H)
    for (xa, xb) in ((36, 63), (64, 91)):
        for t in range(4):
            L.hline(xa, xb, 78 + t, MARBLE[3 if t else 4])
            L.hline(xa, xb, 119 + t, MARBLE[2])
            L.vline(xa + t, 78, 122, MARBLE[3])
            L.vline(xb - t, 78, 122, MARBLE[2])
        for i in range(xb - xa):
            for t in range(4):
                L.set(xa + i, 80 + i * 40 // (xb - xa) + t - 1, MARBLE[3])
                L.set(xb - i, 80 + i * 40 // (xb - xa) + t - 1, MARBLE[3])
    stamp(cv, L)
    # Botte de foin.
    L = layer(W, H)
    L.fill(0, 100, 26, 126, HAY[2])
    for y in range(100, 127):
        for x in range(0, 27):
            if (x * 7 + y * 3) % 11 == 0:
                L.set(x, y, HAY[0])
            elif (x * 5 + y) % 13 == 0:
                L.set(x, y, HAY[4])
    L.hline(0, 26, 100, HAY[4])
    for y in (108, 118):
        L.hline(0, 26, y, WOOD[1])
    stamp(cv, L)
    # Gerbe de blé.
    L = layer(W, H)
    for i in range(10):                                 # tiges serrées : un seul contour autour de la gerbe
        x = 106 + i * 2
        L.vline(x, 98, 126, HAY[1 + i % 3])
        L.vline(x + 1, 98, 126, HAY[2 + i % 2])
    for i in range(7):
        L.ellipse(107 + i * 3, 95 + (i % 2) * 2, 2, 4, HAY[4 if i % 2 else 3])
    L.fill(104, 110, 126, 113, WOOD[2])
    L.hline(104, 126, 110, WOOD[4])
    stamp(cv, L)
    return finish(cv, (64, 125, 62, 3))


def canon():
    W = H = CELL
    cv = Canvas(W, H)
    L = layer(W, H)
    L.ellipse(32, 54, 29, 9, pick(STONE, 0))
    L.fill(3, 48, 61, 54, pick(STONE, 1))
    L.ellipse(32, 48, 29, 9, None, lambda nx, ny: pick(STONE, 4) if ny < -0.2 else pick(STONE, 3))
    for i in range(10):
        a = math.radians(i * 36 + 10)
        for t in range(13, 29):
            L.set(32 + math.cos(a) * t, 48 + math.sin(a) * t * 0.31, pick(STONE, 2))
    L.ellipse(32, 48, 12, 3.8, None, lambda nx, ny: pick(STONE, 3) if ny < 0 else pick(STONE, 2))
    for x in range(4, 61, 7):
        L.vline(x, 50, 54, pick(STONE, 0))
    stamp(cv, L)
    L = layer(W, H)
    L.polygon([(10, 47), (46, 47), (44, 38), (26, 33), (12, 38)], lambda x, y: WOOD[4] if y < 40 else WOOD[3] if y < 44 else WOOD[2])
    for y in (40, 44):
        L.hline(11, 45, y, WOOD[1])
    for x in (16, 28, 40):
        L.set(x, 42, GOLD[3])
        L.set(x, 46, GOLD[2])
    stamp(cv, L)
    L = layer(W, H)
    for (bx, by) in ((50, 46), (57, 46), (53.5, 41)):
        sphere(L, bx, by, 3.6, 3.6, IRON[1:])
    stamp(cv, L)
    L = layer(W, H)
    cylinder(L, (14, 37), (56, 17), 7.5, 5.6, IRON, rings=((0.12, 1.6), (0.45, 1.3), (0.93, 2.0)), bright=2.6)
    sphere(L, 12.5, 38, 4, 4, IRON[1:])
    stamp(cv, L)
    L = layer(W, H)
    ang = math.atan2(17 - 37, 56 - 14)
    for y in range(H):
        for x in range(W):
            dx, dy = x + 0.5 - 56.5, y + 0.5 - 17
            u = dx * math.cos(ang) + dy * math.sin(ang)
            v = -dx * math.sin(ang) + dy * math.cos(ang)
            e = (u / 2.4) ** 2 + (v / 6.4) ** 2
            if e <= 1:
                L.set(x, y, IRON[0] if e < 0.45 else IRON[3])
    stamp(cv, L)
    L = layer(W, H)
    for y in range(H):
        for x in range(W):
            d = math.hypot(x + 0.5 - 24, y + 0.5 - 44)
            if 7.5 < d <= 10:
                a = math.atan2(y - 44, x - 24)
                L.set(x, y, WOOD[4] if math.sin(a + 2.3) > 0.3 else WOOD[3] if math.sin(a + 2.3) > -0.4 else WOOD[2])
    for i in range(8):
        a = math.radians(i * 45)
        for t in range(2, 8):
            L.set(24 + math.cos(a) * t, 44 + math.sin(a) * t, WOOD[3] if i % 2 else WOOD[4])
    sphere(L, 24, 44, 2.5, 2.5, IRON[2:])
    stamp(cv, L)
    return finish(cv)


def bombe():
    W = H = CELL
    cv = Canvas(W, H)
    L = layer(W, H)
    L.ellipse(32, 55, 25, 7, None, lambda nx, ny: pick(DIRT, 3 - (ny + 1) * 1.2))
    for (x, y) in ((14, 55), (46, 57), (24, 59), (40, 52)):
        L.set(x, y, pick(STONE, 4))
        L.set(x + 1, y, pick(STONE, 2))
    stamp(cv, L)
    L = layer(W, H)
    sphere(L, 30, 36, 19, 19, IRON, base=2.4)
    stamp(cv, L)
    L = layer(W, H)                                    # bouchon de mèche
    cylinder(L, (40, 20), (45, 14), 5, 5, IRON, bright=3.6)
    stamp(cv, L)
    L = layer(W, H)                                    # mèche torsadée
    pts = [(45 + i * 0.7, 13 - i * 0.9 + math.sin(i * 0.8) * 1.2) for i in range(10)]
    for i, (x, y) in enumerate(pts):
        L.fill(x - 1, y - 1, x, y, WOOD[4] if i % 2 else WOOD[2])
    stamp(cv, L)
    L = layer(W, H)                                    # étincelle
    sx, sy = 52, 3
    for a in range(8):
        ang = a * math.pi / 4
        for t in range(1, 5 if a % 2 == 0 else 3):
            L.set(sx + math.cos(ang) * t, sy + math.sin(ang) * t, GOLD[3] if t < 3 else RED[3])
    L.fill(sx - 1, sy - 1, sx + 1, sy + 1, (255, 255, 230))
    stamp(cv, L, outline=False)
    return finish(cv)


def rempart():
    """Bloc de rempart : le même appareil de pierres sur toute la case, sans créneaux, pour que des remparts
    voisins se raccordent dans tous les sens."""
    W = H = CELL
    cv = Canvas(W, H)
    L = layer(W, H)
    blocks(L, 0, 0, 63, 63, STONE, bw=16, bh=10, seed=8, base=2.9)
    stamp(cv, L, outline=False)
    rnd = random.Random(3)
    for _ in range(40):                                # mousse
        x, y = rnd.randint(0, 63), rnd.randint(1, 62)
        if rnd.random() < 0.6:
            cv.set(x, y, GREEN[3])
            cv.set(x + 1, y, GREEN[2])
            cv.set(x, y + 1, GREEN[1])
    return finish(cv)


def chapiteau():
    W = H = 3 * CELL
    cv = Canvas(W, H)
    apex = (96, 18)
    # Cordages et piquets.
    L = layer(W, H)
    for (x0, y0, x1, y1) in ((8, 104, 0, 176), (184, 104, 191, 176)):
        for i in range(40):
            L.set(x0 + (x1 - x0) * i / 40, y0 + (y1 - y0) * i / 40, HAY[2])
    stamp(cv, L, outline=False)
    # Toit conique à rayures rouges et blanches, plis ombrés.
    L = layer(W, H)

    def roof(x, y):
        s = (x - apex[0]) / max(1.0, y - apex[1] + 6) * 4.5
        red = int(math.floor(s)) % 2 == 0
        fold = math.cos((s % 1) * math.pi * 2)              # pli : creux sombre entre deux lés
        light = -0.9 * (x - apex[0]) / 96
        pal = RED if red else MARBLE
        return pick(pal, (3.2 if red else 2.8) + fold * 0.8 + light)

    L.polygon([(96, 14), (4, 108), (188, 108)], roof)
    stamp(cv, L)
    # Lambrequin festonné doré.
    L = layer(W, H)
    for i in range(12):
        x = 4 + i * 15.3
        L.polygon([(x, 104), (x + 15.3, 104), (x + 12, 116), (x + 3.3, 116)], gradient(GOLD if i % 2 else RED, 2.8, box=(x, 104, x + 15, 116)))
    L.fill(2, 102, 189, 106, GOLD[3])
    stamp(cv, L)
    # Paroi à rayures verticales, plissée.
    L = layer(W, H)
    for x in range(14, 178):
        k = (x - 14) / 14.0
        red = int(math.floor(k)) % 2 == 0
        fold = math.cos((k % 1) * math.pi * 2)
        pal = RED if red else MARBLE
        light = -1.0 * (x - 96) / 82
        for y in range(116, 178):
            L.set(x, y, pick(pal, (3.0 if red else 2.6) + fold * 0.7 + light))
    stamp(cv, L)
    # Entrée et rideaux noués.
    L = layer(W, H)
    L.polygon([(70, 178), (122, 178), (122, 134), (96, 118), (70, 134)], lambda x, y: (26 + (y - 118) // 8, 14, 24))
    stamp(cv, L)
    for side in (-1, 1):
        L = layer(W, H)
        if side < 0:
            pts = [(64, 128), (84, 120), (76, 160), (82, 178), (64, 178)]
        else:
            pts = [(128, 128), (108, 120), (116, 160), (110, 178), (128, 178)]
        fill_poly(L, pts, RED, 3.0)
        L.fill(64 if side < 0 else 112, 152, 80 if side < 0 else 128, 156, GOLD[3])
        stamp(cv, L)
    # Mât, fanion, étoiles.
    L = layer(W, H)
    cylinder(L, (96, 0), (96, 18), 2, 2, WOOD)
    L.polygon([(98, 1), (122, 7), (116, 10), (122, 14), (98, 16)], lambda x, y: pick(GOLD, 3 - (y - 1) * 0.08))
    stamp(cv, L)
    L = layer(W, H)
    for (x, y) in ((50, 80), (142, 74), (96, 52)):
        for t in range(-4, 5):
            L.set(x + t, y, GOLD[3])
            L.set(x, y + t, GOLD[3])
        for t in range(-2, 3):
            L.set(x + t, y + t, GOLD[4])
            L.set(x + t, y - t, GOLD[4])
    stamp(cv, L)
    L = layer(W, H)
    L.fill(10, 178, 181, 182, pick(WOOD, 2))
    L.hline(10, 181, 178, pick(WOOD, 4))
    stamp(cv, L)
    return finish(cv, (96, 184, 90, 5))


def laboratoire():
    W = H = 2 * CELL
    cv = Canvas(W, H)
    # Cheminée.
    L = layer(W, H)
    blocks(L, 84, 8, 102, 46, STONE, bw=9, bh=6, seed=4)
    L.fill(80, 4, 106, 10, pick(STONE, 3))
    stamp(cv, L)
    # Toit d'ardoise pointu et un peu tordu.
    L = layer(W, H)
    tile_roof(L, [(2, 62), (126, 62), (74, 10), (58, 4)], SLATE, top=4, tile_w=10, tile_h=8, seed=6)
    stamp(cv, L)
    L = layer(W, H)
    L.fill(0, 60, 127, 64, PURPLE[0])
    L.hline(0, 127, 60, PURPLE[3])
    stamp(cv, L)
    # Murs de pierre violacée.
    L = layer(W, H)
    blocks(L, 10, 64, 117, 122, PURPLE, bw=15, bh=9, seed=6, base=2.4)
    stamp(cv, L)
    # Fenêtre ronde luisante.
    L = layer(W, H)
    L.ellipse(38, 86, 15, 15, None, lambda nx, ny: pick(WOOD, 3.4 - (nx + ny)))
    L.ellipse(38, 86, 11, 11, None, lambda nx, ny: pick(TOXIC, 2.4 - (nx + ny) * 0.9 - (nx * nx + ny * ny)))
    L.fill(37, 75, 38, 97, pick(WOOD, 2))
    L.fill(27, 85, 49, 86, pick(WOOD, 2))
    stamp(cv, L)
    # Porte et croix verte lumineuse.
    L = layer(W, H)
    door(L, 72, 84, 28, 38)
    stamp(cv, L)
    L = layer(W, H)
    L.fill(82, 66, 89, 81, TOXIC[1])
    L.fill(77, 70, 94, 77, TOXIC[1])
    L.fill(83, 67, 85, 80, TOXIC[3])
    L.fill(78, 71, 93, 72, TOXIC[3])
    stamp(cv, L)
    # Chaudron bouillonnant et fioles.
    L = layer(W, H)
    sphere(L, 18, 114, 13, 9, IRON[1:])
    L.ellipse(18, 106, 11, 3, None, lambda nx, ny: TOXIC[2] if nx + ny < 0 else TOXIC[1])
    for (x, y, r) in ((14, 103, 2), (21, 101, 1.6)):
        L.ellipse(x, y, r, r, TOXIC[3])
    stamp(cv, L)
    for (x, col) in ((104, TOXIC), (114, [(70, 36, 110), (120, 70, 180), (180, 130, 240), (230, 200, 255)])):
        L = layer(W, H)
        sphere(L, x, 118, 5, 5, col, base=1.6)
        L.fill(x - 1, 108, x + 1, 113, MARBLE[3])
        L.fill(x - 2, 106, x + 2, 107, WOOD[3])
        stamp(cv, L)
    finish(cv, (64, 124, 62, 3))
    # Fumée verte, semi-transparente, après le contour.
    for (x, y, r, a) in ((92, 3, 6, 150), (100, -2, 5, 120), (86, -1, 4, 110)):
        for yy in range(int(y - r), int(y + r) + 1):
            for xx in range(int(x - r), int(x + r) + 1):
                if (xx - x) ** 2 + (yy - y) ** 2 <= r * r and cv.get(xx, yy) is None:
                    cv.set(xx, yy, (140, 236, 140, a))
    return cv


def atelier():
    W = H = 2 * CELL
    cv = Canvas(W, H)
    # Toit de tôle ondulée en pente.
    L = layer(W, H)
    L.polygon([(2, 54), (126, 54), (126, 26), (2, 40)], lambda x, y: pick(IRON, 3.6 + math.cos(x * 0.8) * 1.4 - (x / 126) * 0.8))
    stamp(cv, L)
    # Murs de briques.
    L = layer(W, H)
    blocks(L, 10, 54, 117, 122, BRICK, bw=12, bh=6, seed=9, base=2.6)
    stamp(cv, L)
    # Porte de garage.
    L = layer(W, H)
    L.fill(32, 72, 95, 122, IRON[2])
    stamp(cv, L)
    L = layer(W, H)
    planks(L, 36, 76, 91, 122, WOOD, w=7, vertical=False, base=2.8)
    stamp(cv, L)
    # Enseigne à la clé dorée.
    L = layer(W, H)
    planks(L, 42, 58, 85, 70, WOOD, w=6, vertical=False, nails=False, base=3.2)
    stamp(cv, L)
    L = layer(W, H)
    L.fill(52, 63, 76, 65, GOLD[3])
    L.hline(52, 76, 63, GOLD[4])
    L.ellipse(50, 64, 4, 4, GOLD[3])
    L.ellipse(50, 64, 1.6, 1.6, WOOD[3])
    L.ellipse(78, 64, 3, 3, GOLD[2])
    stamp(cv, L)
    # Gros tuyau de cuivre, coude et vanne rouge.
    L = layer(W, H)
    cylinder(L, (106, 20), (106, 122), 6, 6, COPPER, rings=((0.2, 2), (0.62, 2)))
    cylinder(L, (90, 18), (110, 18), 6, 6, COPPER)
    stamp(cv, L)
    L = layer(W, H)
    for y in range(H):
        for x in range(W):
            d = math.hypot(x + 0.5 - 106, y + 0.5 - 80)
            if 6 <= d <= 9:
                L.set(x, y, pick(RED, 3.4 - (x - 106) / 6 - (y - 80) / 6))
    for a in range(4):
        ang = a * math.pi / 2 + 0.4
        for t in range(1, 7):
            L.set(106 + math.cos(ang) * t, 80 + math.sin(ang) * t, RED[2])
    sphere(L, 106, 80, 2.4, 2.4, IRON[2:])
    stamp(cv, L)
    # Tonneau cerclé.
    L = layer(W, H)
    column(L, 0, 98, 24, 126, WOOD, flutes=False)
    for y in (102, 112, 122):
        L.fill(0, y, 24, y + 1, IRON[3])
    L.ellipse(12, 98, 12, 3, None, lambda nx, ny: pick(WOOD, 3.6 - ny))
    stamp(cv, L)
    return finish(cv, (64, 124, 62, 3))


def dojo():
    W = H = 3 * CELL
    cv = Canvas(W, H)

    def curved_roof(L, x0, x1, ytop, ybot, lift, pal, seed):
        """Toit à la japonaise : bord bas incurvé, coins relevés, rangées de tuiles."""
        mid = (x0 + x1) / 2
        half = (x1 - x0) / 2
        inset = half * 0.22

        def edge(x):
            u = (x - mid) / half
            return ybot - lift * u ** 4

        pts = []
        for i in range(41):
            x = x0 + (x1 - x0) * i / 40
            pts.append((x, edge(x)))
        pts += [(x1 - inset, ytop), (x0 + inset, ytop)]
        rnd = random.Random(seed)

        def color(x, y):
            r = (y - ytop) // 6
            yy = (y - ytop) % 6
            light = -1.0 * (x - mid) / half
            if yy == 5:
                return pick(pal, 0)
            if (x + r * 3) % 9 == 0:
                return pick(pal, 1)
            return pick(pal, 3.0 + light * 0.9 + (0.9 if yy == 0 else 0))
        L.polygon(pts, color)

    L = layer(W, H)                                    # toit supérieur
    curved_roof(L, 34, 158, 26, 62, 10, SLATE, 1)
    stamp(cv, L)
    L = layer(W, H)
    L.fill(52, 18, 140, 27, GOLD[2])
    L.hline(52, 140, 18, GOLD[4])
    for x in (52, 140):
        sphere(L, x, 16, 5, 6, GOLD)
    stamp(cv, L)
    L = layer(W, H)                                    # frise rouge sous le toit
    L.fill(46, 62, 146, 72, RED[2])
    L.hline(46, 146, 62, RED[4])
    for x in range(50, 146, 12):
        L.fill(x, 65, x + 5, 69, GOLD[3])
    stamp(cv, L)
    L = layer(W, H)                                    # toit inférieur
    curved_roof(L, 0, 191, 76, 112, 14, SLATE, 2)
    stamp(cv, L)
    # Murs de papier sur trame de bois sombre.
    L = layer(W, H)
    L.fill(30, 112, 161, 162, PAPER[2])
    for y in range(112, 163):
        for x in range(30, 162):
            if (x - 30) % 12 in (0, 1) or (y - 112) % 12 in (0, 1):
                L.set(x, y, WOOD[1])
            else:
                L.set(x, y, pick(PAPER, 2.6 - (x - 30) / 132))
    stamp(cv, L)
    # Porte coulissante ouverte, tatami à l'intérieur.
    L = layer(W, H)
    L.fill(80, 124, 111, 162, (30, 24, 28))
    L.fill(82, 150, 109, 162, HAY[1])
    for x in range(82, 110, 9):
        L.vline(x, 150, 162, HAY[0])
    stamp(cv, L)
    # Piliers rouges.
    for x0 in (18, 162):
        L = layer(W, H)
        column(L, x0, 110, x0 + 11, 166, RED, flutes=False)
        stamp(cv, L)
    # Lanternes de papier.
    for lx in (56, 136):
        L = layer(W, H)
        L.vline(lx, 112, 118, IRON[1])
        sphere(L, lx, 126, 7, 9, RED, base=2.8, spec=False)
        for y in (120, 126, 132):
            L.hline(lx - 6, lx + 6, y, RED[1])
        L.fill(lx - 3, 134, lx + 3, 136, IRON[2])
        stamp(cv, L)
    # Socle de pierre et marches.
    L = layer(W, H)
    blocks(L, 8, 164, 183, 184, STONE, bw=20, bh=10, seed=12)
    stamp(cv, L)
    L = layer(W, H)
    L.fill(76, 180, 115, 189, pick(STONE, 4))
    L.hline(76, 115, 180, pick(STONE, 5))
    stamp(cv, L)
    return finish(cv, (96, 188, 90, 3))


def chapelle():
    W = H = 2 * CELL
    cv = Canvas(W, H)
    # Croix dorée.
    L = layer(W, H)
    L.fill(62, 0, 65, 18, GOLD[3])
    L.fill(56, 5, 71, 8, GOLD[3])
    L.vline(62, 0, 18, GOLD[4])
    L.hline(56, 71, 5, GOLD[4])
    stamp(cv, L)
    # Flèche du clocher.
    L = layer(W, H)
    tile_roof(L, [(46, 42), (82, 42), (64, 16)], RED, top=16, tile_w=8, tile_h=6, seed=2)
    stamp(cv, L)
    # Tour du clocher et sa cloche.
    L = layer(W, H)
    blocks(L, 50, 42, 77, 66, MARBLE, bw=10, bh=7, seed=3, base=2.8, cracks=False)
    stamp(cv, L)
    L = layer(W, H)
    L.fill(57, 46, 70, 60, (34, 28, 44))
    for y in range(46, 52):
        for x in range(57, 71):
            if (x - 63.5) ** 2 + (y - 52) ** 2 > 7 ** 2:
                L.px[y][x] = None
    sphere(L, 63.5, 55, 4.5, 4.5, GOLD)
    stamp(cv, L)
    # Toit de la nef.
    L = layer(W, H)
    tile_roof(L, [(4, 78), (124, 78), (98, 54), (30, 54)], RED, top=54, tile_w=10, tile_h=7, seed=5)
    stamp(cv, L)
    L = layer(W, H)
    L.fill(2, 76, 125, 80, pick(WOOD, 1))
    L.hline(2, 125, 76, pick(WOOD, 3))
    stamp(cv, L)
    # Murs de pierre blanche.
    L = layer(W, H)
    blocks(L, 18, 80, 109, 122, MARBLE, bw=14, bh=8, seed=14, base=2.8)
    stamp(cv, L)
    # Rosace en vitrail.
    L = layer(W, H)
    glass = [(196, 50, 56), (56, 110, 210), (240, 196, 60), (80, 170, 84), (150, 70, 190), (60, 180, 200)]

    def rose(nx, ny):
        d = math.hypot(nx, ny)
        if d > 0.82:
            return pick(STONE, 4)
        if d < 0.22:
            return GOLD[3]
        seg = int((math.atan2(ny, nx) + math.pi) / (2 * math.pi) * 6) % 6
        return glass[seg]
    L.ellipse(64, 92, 11, 11, None, rose)
    stamp(cv, L)
    # Porte et vitraux étroits.
    L = layer(W, H)
    door(L, 54, 104, 20, 18)
    stamp(cv, L)
    for wx in (30, 90):
        L = layer(W, H)
        window(L, wx, 88, 9, 22, frame=MARBLE, arch=True, cross=False, lit=[(60, 20, 30), (120, 40, 60), (196, 70, 80), (240, 160, 110)])
        stamp(cv, L)
    return finish(cv, (64, 124, 60, 3))


def tuyau():
    """Tuyau de cuivre en arche entre deux regards de pierre, brides boulonnées et vanne rouge (192x128, x8)."""
    W, H = 192, 128
    cv = Canvas(W, H)
    for cx in (36, 156):                               # regards dans le sol
        L = layer(W, H)
        L.ellipse(cx, 112, 28, 11, None, lambda nx, ny: pick(STONE, 4.2 - (ny + 1) * 1.4))
        for i in range(10):
            a = i * math.pi / 5
            for t in range(19, 28):
                L.set(cx + math.cos(a) * t, 112 + math.sin(a) * t * 0.39, pick(STONE, 1))
        L.ellipse(cx, 112, 18, 6.5, (12, 10, 18))
        stamp(cv, L)
    L = layer(W, H)                                    # arche de cuivre
    cx, cy, r_out, r_in = 96, 110, 72, 48
    for y in range(0, 111):
        for x in range(W):
            d = math.hypot(x + 0.5 - cx, (y + 0.5 - cy) * 1.05)
            if r_in <= d <= r_out:
                k = (d - (r_in + r_out) / 2) / ((r_out - r_in) / 2)    # -1 dedans .. 1 dehors
                a = math.atan2(cy - y, x - cx)
                light = math.cos(a - math.radians(125))
                tone = 2.8 + light * 1.4 + (-k) * 0.6 * light + (1.2 if -0.2 < k < 0.25 and light > 0 else 0) - (1.4 if abs(k) > 0.9 else 0)
                L.set(x, y, pick(COPPER, tone))
    stamp(cv, L)
    for ang in (14, 50, 130, 166):                     # brides boulonnées
        L = layer(W, H)
        a = math.radians(ang)
        for t in range(r_in - 4, r_out + 5):
            for w in range(-3, 4):
                x = cx + math.cos(a) * t - math.sin(a) * w
                y = cy - (math.sin(a) * t + math.cos(a) * w) / 1.05
                L.set(x, y, pick(COPPER, 2.2 + (1.4 if w < 0 else 0)))
        for t in (r_in - 1, (r_in + r_out) // 2, r_out + 1):
            sphere(L, cx + math.cos(a) * t, cy - math.sin(a) * t / 1.05, 2.2, 2.2, GOLD)
        stamp(cv, L)
    L = layer(W, H)                                    # vanne rouge au sommet
    cylinder(L, (96, 18), (96, 40), 4, 4, IRON)
    stamp(cv, L)
    L = layer(W, H)
    for y in range(H):
        for x in range(W):
            e = ((x + 0.5 - 96) / 18) ** 2 + ((y + 0.5 - 16) / 7) ** 2
            if 0.55 <= e <= 1:
                L.set(x, y, pick(RED, 4 - (y - 9) / 4))
    for a in range(6):
        ang = a * math.pi / 3
        for t in range(2, 14):
            L.set(96 + math.cos(ang) * t, 16 + math.sin(ang) * t * 0.39, RED[2])
    sphere(L, 96, 16, 4, 2.5, IRON[2:])
    stamp(cv, L)
    return finish(cv)


# ---------------------------------------------------------------- défenses ajoutées : Mortier mystique, Arène
SAND = [(150, 112, 62), (190, 150, 92), (222, 186, 124), (240, 212, 154), (252, 234, 190)]


def muzzle(L, cx, cy, ang, ru, rv, inner, rim):
    for y in range(L.h):
        for x in range(L.w):
            dx, dy = x + 0.5 - cx, y + 0.5 - cy
            u = dx * math.cos(ang) + dy * math.sin(ang)
            v = -dx * math.sin(ang) + dy * math.cos(ang)
            e = (u / ru) ** 2 + (v / rv) ** 2
            if e <= 1:
                L.set(x, y, inner if e < 0.5 else rim)


ARCANE = [(30, 12, 48), (56, 24, 88), (88, 40, 132), (124, 64, 178), (164, 98, 220), (204, 146, 248), (236, 204, 255)]
GLOW = [(150, 40, 220), (200, 80, 255), (240, 150, 255), (255, 220, 255)]
OBSIDIAN = [(16, 12, 26), (30, 24, 44), (46, 38, 66), (66, 56, 92), (92, 80, 122), (124, 112, 156)]


def glyph(L, x, y, kind, col):
    shapes = [((0, 0), (0, 1), (0, 2), (1, 1)), ((0, 0), (1, 1), (2, 0), (1, 2)), ((0, 0), (1, 0), (1, 1), (1, 2), (0, 2)),
              ((1, 0), (0, 1), (2, 1), (1, 2)), ((0, 0), (0, 1), (1, 2), (2, 1), (2, 0))]
    for dx, dy in shapes[kind % len(shapes)]:
        L.set(x + dx, y + dy, col)


def mortier():
    """Mortier mystique : pierre sombre, cercle runique, fût d'améthyste à runes lumineuses, orbes arcaniques."""
    W = H = 2 * CELL
    cv = Canvas(W, H)
    # Plateforme d'obsidienne.
    L = layer(W, H)
    L.ellipse(64, 100, 58, 18, pick(OBSIDIAN, 0))
    blocks(L, 6, 84, 121, 100, OBSIDIAN, bw=14, bh=8, seed=4, base=2.6, cracks=False)
    L.ellipse(64, 84, 58, 18, None, lambda nx, ny: pick(OBSIDIAN, 4) if ny < -0.25 else pick(OBSIDIAN, 3))
    for y in range(84, 118):
        for x in range(6, 122):
            nx, ny = (x - 64) / 58, (y - 100) / 18
            if L.get(x, y) and nx * nx + ny * ny > 1 and y > 100:
                L.px[y][x] = None
    # Cercle runique lumineux gravé dans la dalle.
    for y in range(64, 104):
        for x in range(4, 124):
            nx, ny = (x + 0.5 - 64) / 50, (y + 0.5 - 85) / 15
            d = math.hypot(nx, ny)
            if 0.93 < d < 1.0 or 0.70 < d < 0.75:
                L.set(x, y, GLOW[1] if ny < 0 else GLOW[0])
    rnd = random.Random(11)
    for i in range(12):
        a = i * math.pi / 6 + 0.2
        glyph(L, 64 + math.cos(a) * 42 - 1, 85 + math.sin(a) * 12.5 - 1, rnd.randint(0, 4), GLOW[2])
    # Branches de l'étoile du cercle.
    for i in range(5):
        a1, a2 = i * 2 * math.pi / 5 - math.pi / 2, (i + 2) * 2 * math.pi / 5 - math.pi / 2
        for t in range(41):
            k = t / 40
            x = 64 + (math.cos(a1) * (1 - k) + math.cos(a2) * k) * 36
            y = 85 + (math.sin(a1) * (1 - k) + math.sin(a2) * k) * 10.8
            L.set(x, y, GLOW[0])
    stamp(cv, L)
    # Grappe de cristaux d'améthyste (gauche).
    L = layer(W, H)
    for (x0, w, top, lean) in ((14, 8, 58, -3), (22, 9, 50, 1), (30, 7, 64, 4), (19, 6, 70, -5)):
        L.polygon([(x0, 86), (x0 + w, 86), (x0 + w + lean * 0.5, top + 6), (x0 + w / 2 + lean, top), (x0 + lean * 0.5, top + 6)],
                  lambda x, y, x0=x0, w=w: pick(ARCANE, 5.2 - (x - x0) / w * 2.4 - (y - 50) / 40))
    stamp(cv, L)
    L = layer(W, H)
    for (x, y) in ((24, 56), (25, 57), (16, 64), (32, 68)):
        L.set(x, y, GLOW[3])
    stamp(cv, L, outline=False)
    # Orbes arcaniques en réserve (droite).
    L = layer(W, H)
    for (bx, by) in ((96, 88), (110, 88), (103, 78)):
        sphere(L, bx, by, 7, 7, ARCANE[1:])
    stamp(cv, L)
    L = layer(W, H)
    for (bx, by) in ((96, 88), (110, 88), (103, 78)):
        L.fill(bx - 1, by - 1, bx, by, GLOW[2])
    stamp(cv, L, outline=False)
    # Socle d'obsidienne à liserés dorés.
    L = layer(W, H)
    L.polygon([(38, 92), (88, 92), (86, 72), (66, 64), (42, 70)],
              lambda x, y: OBSIDIAN[4] if y < 74 else OBSIDIAN[3] if y < 84 else OBSIDIAN[2])
    for y in (78, 86):
        L.hline(40, 87, y, GOLD[2])
    for x in (46, 62, 78):
        L.set(x, 82, GLOW[2]); L.set(x, 90, GLOW[1])
    stamp(cv, L)
    # Fût d'améthyste.
    a, b = (60, 78), (74, 34)
    L = layer(W, H)
    cylinder(L, a, b, 14, 18, ARCANE, rings=((0.18, 2.4), (0.55, 1.8), (0.9, 2.6)), bright=3.4)
    sphere(L, 58.5, 80, 13, 11, ARCANE[1:])
    stamp(cv, L)
    # Bagues dorées et runes lumineuses sur le fût.
    ang = math.atan2(b[1] - a[1], b[0] - a[0])
    L = layer(W, H)
    ux, uy = math.cos(ang), math.sin(ang)
    nx_, ny_ = -uy, ux
    Lb = math.hypot(b[0] - a[0], b[1] - a[1])
    for (t, w) in ((0.18, 1.2), (0.55, 1.0), (0.9, 1.4)):
        r = 14 + 4 * t
        for d10 in range(int(-r * 10), int(r * 10) + 1):
            d = d10 / 10
            for k in (-w, 0, w):
                x = a[0] + ux * (t * Lb + k) + nx_ * d
                y = a[1] + uy * (t * Lb + k) + ny_ * d
                L.set(x, y, GOLD[3] if d < 0 else GOLD[1])
    stamp(cv, L, outline=False)
    L = layer(W, H)
    for i, (t, d) in enumerate(((0.33, -8), (0.38, 1), (0.42, 9), (0.70, -6), (0.74, 4), (0.78, 12))):
        x = a[0] + ux * t * Lb + nx_ * d
        y = a[1] + uy * t * Lb + ny_ * d
        glyph(L, x - 1, y - 1, i, GLOW[3] if d < 0 else GLOW[2])
    stamp(cv, L, outline=False)
    # Bouche : tourbillon d'énergie.
    L = layer(W, H)
    muzzle(L, b[0] + 0.5, b[1], ang, 4.2, 17.5, ARCANE[0], GOLD[3])
    stamp(cv, L)
    L = layer(W, H)
    muzzle(L, b[0] + 1.0, b[1] + 0.5, ang, 3, 13, GLOW[3], GLOW[1])
    stamp(cv, L, outline=False)
    # Gemme du tourillon.
    L = layer(W, H)
    sphere(L, 54, 66, 6, 6, [(90, 10, 90), (160, 30, 170), (220, 80, 230), (255, 160, 255), (255, 230, 255)])
    stamp(cv, L)
    # Volutes d'énergie violette et étincelles.
    L = layer(W, H)
    wisp = [GLOW[0], GLOW[1], GLOW[2]]
    for (sx, sy, r) in ((92, 4, 2.6), (89, 9, 3.6), (84, 15, 4.6), (79, 22, 5.6)):
        L.ellipse(sx, sy, r, r * 0.85, None, lambda nx, ny: pick(wisp, 2 - (nx + ny + 1)))
    stamp(cv, L)
    L = layer(W, H)
    for (sx, sy, n) in ((66, 12, 3), (100, 18, 2), (58, 24, 2), (104, 6, 2)):
        for k in range(-n, n + 1):
            L.set(sx + k, sy, GLOW[3] if abs(k) < 2 else GLOW[2])
            L.set(sx, sy + k, GLOW[3] if abs(k) < 2 else GLOW[2])
    stamp(cv, L, outline=False)
    return finish(cv, (64, 104, 60, 6))


def arene():
    W = H = 3 * CELL
    cv = Canvas(W, H)
    cx, rx, ry = 96, 88, 24
    top_cy, height = 44, 104
    # Mâts et bannières derrière (sur le bord arrière).
    for px in (40, 96, 152):
        th = math.asin((px - cx) / rx)
        base_y = top_cy - ry * math.cos(th)
        L = layer(W, H)
        L.fill(px, base_y - 26, px + 1, base_y + 2, WOOD[3])
        L.vline(px, base_y - 26, base_y + 2, WOOD[4])
        sphere(L, px + 0.5, base_y - 28, 2.2, 2.2, GOLD)
        stamp(cv, L)
        L = layer(W, H)
        L.polygon([(px + 2, base_y - 25), (px + 22, base_y - 21), (px + 16, base_y - 17), (px + 22, base_y - 13), (px + 2, base_y - 12)],
                  lambda x, y: RED[3] if y < base_y - 19 else RED[2])
        L.fill(px + 6, base_y - 21, px + 9, base_y - 17, GOLD[3])
        stamp(cv, L)
    # Dessus : corniche, gradins, sable.
    L = layer(W, H)
    L.ellipse(cx, top_cy, rx, ry, None, lambda nx, ny: pick(CREAM, 3.6 - nx * 0.8))
    stamp(cv, L)
    L = layer(W, H)
    rings = 7
    for k in range(rings):
        r = 80 - k * 4
        cy = top_cy + 1 + k * 0.9
        tone = 3.2 - (k % 2) * 1.0 - k * 0.12
        L.ellipse(cx, cy, r, r * ry / rx * 0.95, None, lambda nx, ny, t=tone: pick(CREAM, t - nx * 0.6 + (0.8 if ny < -0.9 else 0)))
    # Spectateurs : petites taches colorées sur les gradins du fond.
    rnd = random.Random(7)
    crowd = [RED[3], BLUE[3], GOLD[3], GREEN[3], PURPLE[4], (240, 220, 200)]
    for _ in range(90):
        a = rnd.uniform(math.pi * 1.05, math.pi * 1.95)
        r = rnd.uniform(58, 78)
        x, y = cx + math.cos(a) * r, top_cy + 3 + math.sin(a) * r * ry / rx * 0.95
        L.set(x, y, rnd.choice(crowd))
        L.set(x, y - 1, (226, 178, 140))
    stamp(cv, L, outline=False)
    L = layer(W, H)
    L.ellipse(cx, top_cy + 7, 50, 12.5, None, lambda nx, ny: pick(SAND, 3.2 - ny * 0.9 - nx * 0.4))
    for (sx, sy) in ((80, 52), (108, 48), (96, 55), (70, 47), (118, 54)):
        L.set(sx, sy, SAND[1]); L.set(sx + 1, sy, SAND[1])
    stamp(cv, L)
    # Deux gladiateurs (silhouettes) dans le sable.
    for (gx, flip) in ((86, 1), (106, -1)):
        L = layer(W, H)
        L.fill(gx - 1, top_cy + 2, gx + 1, top_cy + 7, IRON[4])
        L.fill(gx - 1, top_cy, gx + 1, top_cy + 1, GOLD[3])
        L.hline(gx + flip * 2, gx + flip * 5, top_cy + 3, IRON[6])
        stamp(cv, L)
    # Mur extérieur courbe : deux étages d'arcades, plinthe.
    L = layer(W, H)
    O = layer(W, H)                                    # ouvertures (posées ensuite avec leur contour)
    P = 22
    for y in range(top_cy - ry, top_cy + height + ry + 1):
        for x in range(cx - rx, cx + rx + 1):
            s = (x + 0.5 - cx) / rx
            if abs(s) > 1:
                continue
            th = math.asin(s)
            ytop = top_cy + ry * math.cos(th)
            v = y - ytop
            if v < 0 or v > height:
                continue
            u = th * rx
            tone = 2.9 - 1.5 * s - (0.9 if abs(s) > 0.93 else 0)
            # Bandeaux horizontaux.
            if v < 7 or 44 <= v < 50 or v >= 94:
                c = pick(CREAM, tone + (1.0 if v in (0, 44, 94) else 0) - (1.2 if v in (6, 49) else 0))
                if v >= 94 and int(u + 400) % 14 == 0:
                    c = pick(CREAM, 0)
                L.set(x, y, c)
                continue
            # Appareil de pierres.
            row = int(v // 8)
            joint = (int(v) % 8 == 7) or int(u + 400 + (row % 2) * 6) % 12 == 0
            c = pick(CREAM, tone - (1.1 if joint else 0))
            L.set(x, y, c)
            # Arcades.
            loc = ((u + P / 2) % P) - P / 2
            half = P * (0.30 if v < 44 else 0.34)
            t0, t1 = (12, 42) if v < 44 else (56, 92)
            gate = abs(u) < 17 and v >= 54
            if 17 <= abs(u) < 33 and v >= 50:
                continue
            if gate:
                loc, half, t0, t1 = u, 15, 54, 94
            if abs(loc) <= half and t0 <= v <= t1:
                yc = t0 + half
                if v >= yc or (loc ** 2 + (v - yc) ** 2) <= half * half:
                    if gate:
                        inside = (int(loc + 40) % 5 == 0) or (int(v) % 6 == 0)
                        O.set(x, y, IRON[4] if inside else (24, 18, 26))
                    else:
                        depth = 1.0 - (v - t0) / (t1 - t0)
                        O.set(x, y, (40 + int(20 * depth), 30 + int(14 * depth), 40) if loc < half * 0.5 else (24, 18, 30))
    stamp(cv, L)
    stamp(cv, O)
    # Bannières rouges dans quelques arcades du haut.
    for u0 in (-66, -22, 22, 66):
        th = u0 / rx
        x0 = cx + rx * math.sin(th)
        ytop = top_cy + ry * math.cos(th)
        w = max(3, int(5 * math.cos(th)))
        L = layer(W, H)
        L.fill(x0 - w, ytop + 14, x0 + w, ytop + 36, RED[3])
        L.vline(x0 - w, ytop + 14, ytop + 36, RED[4])
        L.polygon([(x0 - w, ytop + 36), (x0 + w + 1, ytop + 36), (x0 + 0.5, ytop + 41)], RED[2])
        L.fill(x0 - 1, ytop + 22, x0 + 1, ytop + 25, GOLD[3])
        stamp(cv, L)
    # Écu aux épées croisées au-dessus de la porte.
    L = layer(W, H)
    gy = top_cy + ry + 49
    L.polygon([(cx - 9, gy - 12), (cx + 10, gy - 12), (cx + 10, gy - 1), (cx + 0.5, gy + 9), (cx - 9, gy - 1)],
              lambda x, y: RED[3] if x < cx else RED[2])
    stamp(cv, L)
    L = layer(W, H)
    for d in (-1, 1):
        for t in range(-8, 9):
            L.set(cx + t * d, gy - 4 + t * 0.9, IRON[6] if t < 5 else GOLD[3])
            L.set(cx + t * d + 1, gy - 4 + t * 0.9, IRON[4] if t < 5 else GOLD[2])
        L.fill(cx + 4 * d - 2, gy + 2, cx + 4 * d + 2, gy + 3, GOLD[3])
    stamp(cv, L)
    # Torches de chaque côté de la porte.
    for tx in (cx - 25, cx + 25):
        L = layer(W, H)
        ty = top_cy + ry + 66
        L.fill(tx - 1, ty, tx + 1, ty + 8, WOOD[2])
        L.fill(tx - 2, ty - 1, tx + 2, ty, IRON[3])
        stamp(cv, L)
        L = layer(W, H)
        L.ellipse(tx, ty - 5, 3, 5, None, lambda nx, ny: (255, 240, 150) if ny > 0.1 and abs(nx) < 0.5 else (255, 150, 50) if ny > -0.4 else (220, 70, 30))
        stamp(cv, L)
    return finish(cv, (96, top_cy + height + ry - 2, 92, 8))


BUILDINGS = {
    "Maison": (maison, 1), "Banque": (banque, 1), "Ferme": (ferme, 1),
    "Canon": (canon, 1), "Bombe": (bombe, 1), "Rempart": (rempart, 1),
    "Chapiteau": (chapiteau, 1), "Laboratoire": (laboratoire, 1), "Atelier": (atelier, 1),
    "Dojo": (dojo, 1), "Chapelle": (chapelle, 1), "Tuyau_ia": (tuyau, 8),
    "Mortier": (mortier, 1), "Arene": (arene, 1),
}


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    only = sys.argv[2:] if len(sys.argv) > 2 else list(BUILDINGS)
    for name in only:
        make, scale = BUILDINGS[name]
        make().image(scale).save(os.path.join(OUT_DIR, name + ".png"))
    print(f"{len(only)} bâtiments écrits dans {OUT_DIR}")


if __name__ == "__main__":
    main()
