# -*- coding: utf-8 -*-
"""
Génère le sol de la carte (pixel art, même style que la forêt : 16 pixels « art » par case, agrandis x4
=> 64 px par case) et la lisière qui fait le lien entre l'herbe de la carte et le sol de la forêt.

Sorties (dans Assets/Sprites/Terrain/, ou dans le dossier passé en argument) :
  Grass.png       : herbe raccordable de PERIOD x PERIOD cases, découpée en une tuile par case
                    par TerrainSetupTool (la case (x, y) de la carte reçoit la tuile (x % PERIOD, y % PERIOD)).
  EdgeSide.png    : bande de lisière (PERIOD cases de long, 1 de profondeur), carte en bas, forêt en haut.
  EdgeCorner.png  : coin extérieur de la lisière (1 case), coin de la carte en bas à gauche.

Usage : python Tools/ArtGen/terrain.py [dossier]
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
from pixelart import Canvas, band  # noqa: E402

SCALE = 4
CELL = 16
PERIOD = 10
OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Sprites", "Terrain")

# ---------------------------------------------------------------- palette
# Vert prairie un peu jaune, moins saturé que l'ancienne herbe : plus clair que le sol de la forêt
# (38..64 de vert-bleu) pour que la carte se lise, assez doux pour laisser ressortir bâtiments et unités.
GRASS = [(68, 118, 60), (82, 136, 66), (98, 152, 72), (116, 168, 80), (144, 188, 94)]
STONE = [(92, 98, 94), (128, 134, 124), (162, 166, 150)]
FLOWERS = [(236, 232, 214), (250, 216, 84), (226, 120, 150), (150, 170, 236)]
FOREST_SHADE = (24, 44, 32)   # ombre de la lisière sur le sol de la forêt


def periodic_noise(n, cells, seed):
    """Bruit lissé raccordable sur n pixels (cells x cells points de contrôle)."""
    rnd = random.Random(seed)
    grid = [[rnd.random() for _ in range(cells)] for _ in range(cells)]

    def value(x, y):
        fx, fy = (x % n) / n * cells, (y % n) / n * cells
        x0, y0 = int(fx) % cells, int(fy) % cells
        x1, y1 = (x0 + 1) % cells, (y0 + 1) % cells
        tx, ty = fx - int(fx), fy - int(fy)
        tx, ty = tx * tx * (3 - 2 * tx), ty * ty * (3 - 2 * ty)
        a = grid[y0][x0] * (1 - tx) + grid[y0][x1] * tx
        b = grid[y1][x0] * (1 - tx) + grid[y1][x1] * tx
        return a * (1 - ty) + b * ty
    return value


def grass_field():
    n = PERIOD * CELL
    rnd = random.Random(11)
    cv = Canvas(n, n)
    large = periodic_noise(n, 5, 21)     # grandes plaques plus claires ou plus sombres
    medium = periodic_noise(n, 20, 22)

    def wset(x, y, c):
        cv.set(x % n, y % n, c)

    for y in range(n):
        for x in range(n):
            t = 0.55 + large(x, y) * 1.5 + medium(x, y) * 0.7
            cv.set(x, y, GRASS[band(x, y, t, 3)])

    # Touffes : brins clairs éclairés en haut à gauche, pied sombre.
    for _ in range(420):
        x, y = rnd.randrange(n), rnd.randrange(n)
        height = rnd.choice((2, 2, 3))
        light = GRASS[4] if large(x, y) > 0.55 else GRASS[3]
        for j in range(height):
            wset(x, y - j, light if j == height - 1 else GRASS[3] if j else GRASS[2])
        wset(x - 1, y - 1, GRASS[3])
        wset(x + 1, y - 1, GRASS[2])
        wset(x, y + 1, GRASS[0])
        wset(x + 1, y + 1, GRASS[0])
    # Petits creux d'ombre.
    for _ in range(140):
        x, y = rnd.randrange(n), rnd.randrange(n)
        wset(x, y, GRASS[0])
        wset(x + 1, y, GRASS[1])
    # Fleurs isolées, par petits groupes de 1 à 3.
    for _ in range(26):
        x, y = rnd.randrange(n), rnd.randrange(n)
        color = FLOWERS[rnd.randrange(len(FLOWERS))]
        for _ in range(rnd.randint(1, 3)):
            fx, fy = x + rnd.randint(-2, 2), y + rnd.randint(-2, 2)
            wset(fx, fy, color)
            wset(fx, fy + 1, GRASS[0])
    # Cailloux.
    for _ in range(12):
        x, y = rnd.randrange(n), rnd.randrange(n)
        wset(x, y, STONE[2])
        wset(x + 1, y, STONE[1])
        wset(x, y + 1, STONE[0])
        wset(x + 1, y + 1, STONE[0])
        wset(x + 2, y + 1, GRASS[0])
    return cv


def lip_height(u, length, rnd_terms):
    """Profondeur de l'herbe qui déborde sur la forêt, nulle variation aux extrémités (raccord avec les coins)."""
    h = 5.0
    for k, amp, phase in rnd_terms:
        h += amp * math.sin(2 * math.pi * k * u / length + phase) - amp * math.sin(phase)
    return h


def draw_edge(cv, depth_of, along_of, lip, rnd, blade_spots, tuft_spots):
    """Lisière : bord d'herbe irrégulier, liseré sombre, ombre sur la forêt, brins et touffes qui dépassent.

    depth_of(x, y) : distance à la carte en pixels art ; along_of(x, y) : position le long du bord.
    """
    texture = periodic_noise(max(cv.w, cv.h), max(2, max(cv.w, cv.h) // 8), 51)
    for y in range(cv.h):
        for x in range(cv.w):
            d = depth_of(x, y)
            if d is None:
                continue
            h = lip(along_of(x, y))
            if d < h - 1:
                # Même herbe que la carte, qui s'assombrit vers le bord (l'herbe s'éclaircit sous les arbres).
                t = 0.8 + texture(x, y) * 1.3 - 0.8 * d / max(1.0, h)
                cv.set(x, y, GRASS[band(x, y, t, 3)])
            elif d < h:
                cv.set(x, y, GRASS[0])
            elif d < h + 1.5:
                cv.set(x, y, FOREST_SHADE + (110,))
            elif d < h + 3:
                cv.set(x, y, FOREST_SHADE + (50,))

    for x, y, height in blade_spots:
        for j in range(height):
            color = GRASS[3] if j == height - 1 else GRASS[2]
            cv.set(x, y - j, color)
        cv.set(x - 1, y - height + 1, GRASS[1])
    for _ in range(cv.w * cv.h // 40):              # petites touffes dans l'herbe de la lisière
        x, y = rnd.randrange(cv.w), rnd.randrange(cv.h)
        d = depth_of(x, y)
        if d is not None and 1 <= d < lip(along_of(x, y)) - 2:
            cv.set(x, y, GRASS[3])
            cv.set(x, y + 1, GRASS[0])
    for x, y in tuft_spots:
        cv.set(x, y, GRASS[2])
        cv.set(x - 1, y - 1, GRASS[3])
        cv.set(x + 1, y - 1, GRASS[1])
        cv.set(x, y - 1, GRASS[3])
        cv.set(x, y - 2, GRASS[4])
        cv.set(x, y + 1, FOREST_SHADE + (120,))
        cv.set(x + 1, y + 1, FOREST_SHADE + (120,))


def edge_side():
    length = PERIOD * CELL
    rnd = random.Random(31)
    terms = [(k, rnd.uniform(1.2, 2.0) / k ** 0.5, rnd.uniform(0, 2 * math.pi)) for k in (2, 3, 5, 8, 13, 21)]
    cv = Canvas(length, CELL)
    bottom = CELL - 1

    def depth(x, y):
        return bottom - y

    def along(x, y):
        return x

    def lip(u):
        return lip_height(u, length, terms)

    blades = []
    for _ in range(70):
        x = rnd.randrange(2, length - 2)
        top = bottom - max(1, int(lip(x)))
        blades.append((x, top, rnd.randint(2, 4)))
    tufts = []
    for _ in range(9):
        x = rnd.randrange(3, length - 3)
        tufts.append((x, bottom - max(1, int(lip(x))) - rnd.randint(4, 8)))
    draw_edge(cv, depth, along, lip, rnd, blades, tufts)
    return cv


def edge_corner():
    rnd = random.Random(41)
    cv = Canvas(CELL, CELL)
    bottom = CELL - 1

    def depth(x, y):
        return math.hypot(x + 0.5, bottom - y + 0.5) - 0.5

    def along(x, y):
        return 0

    def lip(u):
        return 5.0

    blades = [(4, bottom - 4, 3), (2, bottom - 5, 2)]
    draw_edge(cv, depth, along, lip, rnd, blades, [])
    return cv


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    grass_field().image(SCALE).save(os.path.join(OUT_DIR, "Grass.png"))
    edge_side().image(SCALE).save(os.path.join(OUT_DIR, "EdgeSide.png"))
    edge_corner().image(SCALE).save(os.path.join(OUT_DIR, "EdgeCorner.png"))
    print(f"Herbe {PERIOD}x{PERIOD} cases, lisière : {OUT_DIR}")


if __name__ == "__main__":
    main()
