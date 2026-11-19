"""
Générateur des sprites du jeu (pixel art, 16 px = 1 case).

    python Tools/sprite_generator/generate.py

Écrit une planche PNG + un JSON de découpe par entité dans Assets/Sprites/Redesign/.
L'import et le câblage dans Unity se font ensuite depuis l'éditeur (voir CLAUDE.md).
Tout est déterministe : relancer le script redonne exactement les mêmes images.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
from pixel import Canvas, Sheet, mix, rgba, OUTLINE  # noqa: E402

OUT_DIR = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Sprites", "Redesign")

# ----------------------------------------------------------------------------
# Palette
# ----------------------------------------------------------------------------
STONE_L, STONE_M, STONE_D, STONE_DD = (178, 172, 160), (138, 132, 124), (98, 94, 92), (66, 62, 64)
WOOD_L, WOOD_M, WOOD_D = (170, 112, 62), (128, 80, 44), (86, 52, 32)
ROOF_L, ROOF_M, ROOF_D = (214, 92, 66), (172, 62, 50), (120, 40, 40)
PLASTER_L, PLASTER_M, PLASTER_D = (240, 226, 192), (214, 194, 156), (180, 156, 120)
GLASS, GLASS_D = (126, 190, 226), (70, 120, 170)
WARM_LIGHT = [(255, 222, 120), (255, 206, 96), (255, 232, 150), (250, 214, 110)]
GOLD, GOLD_D = (246, 198, 74), (190, 132, 40)
METAL_L, METAL_M, METAL_D = (176, 182, 196), (120, 126, 142), (74, 78, 94)
ELIXIR_L, ELIXIR_M, ELIXIR_D, ELIXIR_DD = (250, 170, 255), (216, 92, 232), (164, 52, 196), (112, 28, 150)
FIRE = [(255, 244, 170), (255, 196, 64), (240, 110, 36), (190, 52, 30)]
INTERIOR = (42, 30, 34)
SHADOW = (0, 0, 0, 70)


# ============================================================================
# MAISON (4x4 cases : 64 x 64 + 16 px au-dessus pour le toit et la fumée)
# ============================================================================
def draw_house(stage, frame):
    c = Canvas(64, 80)
    # Ombre au sol
    c.ellipse(32, 77, 31, 3, SHADOW)

    # Fondations en pierre
    c.rect(3, 66, 60, 76, STONE_M)
    c.hline(3, 60, 66, STONE_L)
    c.hline(3, 60, 71, STONE_D)
    for x in range(3, 61, 7):
        c.vline(x, 67, 70, STONE_D)
    for x in range(6, 61, 7):
        c.vline(x, 72, 76, STONE_D)
    c.hline(3, 60, 76, STONE_DD)

    # Murs en torchis + colombages
    c.rect(6, 38, 57, 65, PLASTER_M)
    c.rect(6, 38, 20, 65, PLASTER_L)
    c.rect(50, 38, 57, 65, PLASTER_D)
    for x in (6, 7, 56, 57):
        c.vline(x, 38, 65, WOOD_D)
    c.rect(30, 38, 33, 49, WOOD_M)
    c.rect(6, 50, 57, 51, WOOD_M)
    c.hline(6, 57, 51, WOOD_D)

    # Fenêtres (lumière qui vacille)
    light = WARM_LIGHT[frame % 4]
    for wx in (11, 42):
        c.rect(wx - 1, 41, wx + 11, 49, WOOD_D)
        c.rect(wx, 42, wx + 10, 48, light)
        c.rect(wx, 42, wx + 3, 44, mix(light, (255, 255, 255), 0.5))
        c.vline(wx + 5, 42, 48, WOOD_D)
        c.hline(wx, wx + 10, 45, WOOD_D)
        c.hline(wx - 2, wx + 12, 49, WOOD_L)  # rebord

    # Porte en arc
    c.rect(26, 53, 37, 65, WOOD_D)
    c.rect(27, 54, 36, 65, WOOD_M)
    c.rect(28, 52, 35, 53, WOOD_D)
    for x in (29, 32, 35):
        c.vline(x, 55, 65, WOOD_D)
    c.put(34, 60, GOLD)
    c.hline(25, 38, 65, STONE_D)

    # Toit en tuiles (vue de 3/4)
    roof = [(9, 13), (54, 13), (63, 40), (0, 40)]
    c.polygon(roof, ROOF_M)
    for row, y in enumerate(range(15, 41, 4)):
        t = (y - 13) / 27
        x0, x1 = int(9 - 9 * t), int(54 + 9 * t)
        c.hline(x0, x1, y, ROOF_D)
        off = 2 if row % 2 else 0
        for x in range(x0 + off, x1, 5):
            c.put(x, y - 1, ROOF_D)
            c.put(x + 1, y - 3, ROOF_L)
    c.polygon([(9, 13), (24, 13), (14, 40), (0, 40)], (255, 255, 255, 28))  # reflet
    c.rect(9, 11, 54, 13, ROOF_D)  # faîtage
    c.hline(9, 54, 11, ROOF_L)
    c.hline(0, 63, 40, ROOF_D)
    c.hline(0, 63, 41, (0, 0, 0, 60))

    # Cheminée
    c.rect(44, 4, 51, 20, STONE_M)
    c.rect(44, 4, 46, 20, STONE_L)
    c.rect(43, 3, 52, 5, STONE_D)
    for y in (9, 14):
        c.hline(44, 51, y, STONE_D)

    rng = random.Random(11)
    if stage >= 1:
        c.crack(12, 54, 8, STONE_DD, seed=3)
        c.crack(50, 39, 9, STONE_DD, seed=4)
        c.crack(40, 67, 6, STONE_DD, seed=5, dx=1, dy=0.3)
        c.rect(36, 24, 38, 25, INTERIOR)  # tuile manquante
        c.line(12, 43, 16, 47, (255, 255, 255))  # vitre fêlée
        c.line(14, 42, 13, 48, (255, 255, 255))
    if stage >= 2:
        c.blob(20, 26, 5, INTERIOR, seed=21)
        c.line(16, 23, 25, 29, WOOD_D)
        c.line(15, 28, 24, 22, WOOD_D)
        c.rect(11, 42, 21, 48, INTERIOR)  # fenêtre brisée
        for i in range(3):
            c.line(11 + i * 4, 42, 13 + i * 3, 46, GLASS)
        c.crack(24, 39, 12, STONE_DD, seed=22)
        c.crack(58, 56, 8, STONE_DD, seed=23, dx=-1, dy=0.5)
        draw_flames(c, 20, 23, 3, frame, seed=1)
    if stage >= 3:
        c.polygon([(9, 13), (33, 13), (28, 22), (14, 33), (0, 40), (0, 34)], INTERIOR)
        c.line(12, 15, 30, 30, WOOD_D)
        c.line(4, 33, 26, 16, WOOD_M)
        c.blob(53, 48, 6, INTERIOR, seed=31)  # pan de mur effondré
        c.rect(42, 42, 52, 48, INTERIOR)
        c.line(27, 54, 35, 58, WOOD_D)  # porte enfoncée
        for i in range(10):
            c.put(rng.randint(4, 20), rng.randint(72, 77), rng.choice((STONE_M, STONE_D, WOOD_M)))
        draw_flames(c, 16, 26, 5, frame, seed=2)
        draw_flames(c, 49, 46, 4, frame + 2, seed=3)

    c.outline()

    # Marge au-dessus pour la fumée
    full = Canvas(64, 90)
    full.paste(c, 0, 10)
    smoke = [(236, 236, 236), (196, 192, 188), (126, 122, 120), (70, 66, 68)][stage]
    for k in range(3):
        t = ((frame + k * 1.33) % 4) / 4.0
        y = 12 - t * 12
        x = 48 + math.sin((t + k) * 3) * 1.5 + t * 4
        r = 1.8 + t * 3 + stage * 0.5
        full.blob(x, y, r, rgba(smoke, int(230 * (1 - t * 0.8))), seed=k * 7 + frame, jag=0.2)
    return full


def draw_flames(c, cx, cy, size, frame, seed):
    rng = random.Random(seed * 100 + frame)
    for i in range(size + 2):
        x = cx + rng.randint(-size, size)
        h = rng.randint(size, size * 2 + 1)
        for k in range(h):
            col = FIRE[min(3, int(k / h * 4))]
            w = max(0, int((1 - k / h) * 2))
            c.hline(x - w, x + w, cy - k + size // 2, col)


def draw_rubble(w, h, seed, colors):
    c = Canvas(w, h)
    rng = random.Random(seed)
    c.ellipse(w / 2, h - 3, w / 2 - 1, 3, SHADOW)
    for _ in range(w * 2):
        x = rng.gauss(w / 2, w / 5)
        bump = (1 - abs(x - w / 2) / (w / 2)) * (h - 6)
        y = h - 4 - rng.random() * max(1, bump)
        s = rng.randint(1, 3)
        c.rect(x, y, x + s, y + s - 1, rng.choice(colors))
    c.outline()
    return c


# ============================================================================
# EXTRACTEUR D'ÉLIXIR (2x2 cases : 32 x 32 + 12 px au-dessus)
# ============================================================================
def draw_elixir(stage, frame):
    c = Canvas(32, 44)
    c.ellipse(16, 41, 15, 2.5, SHADOW)

    # Flaque d'élixir qui grandit avec les dégâts
    if stage >= 2:
        pw = 5 + stage * 3 + (frame % 2)
        c.ellipse(20, 41, pw, 2, ELIXIR_D)
        c.ellipse(19, 40.5, pw - 2, 1, ELIXIR_M)

    # Socle en bois sur pieds de pierre
    c.rect(2, 34, 29, 39, WOOD_M)
    c.hline(2, 29, 34, WOOD_L)
    c.hline(2, 29, 39, WOOD_D)
    for x in (8, 15, 22):
        c.vline(x, 35, 38, WOOD_D)
    c.rect(3, 39, 6, 41, STONE_M)
    c.rect(25, 39, 28, 41, STONE_M)

    # Cuve en verre
    level = [9, 11, 18, 27][stage]
    tank_l, tank_r, tank_t, tank_b = 6, 25, 7, 33
    c.rect(tank_l, tank_t, tank_r, tank_b, (196, 226, 240, 170))
    for x in range(tank_l + 1, tank_r):
        slosh = math.sin(frame * math.pi / 3) * (x - 15.5) / 10
        wave = math.sin(x * 0.7 + frame * math.pi / 1.5) * 1.3 + slosh
        top = int(round(level + wave))
        for y in range(max(top, tank_t + 1), tank_b):
            col = ELIXIR_M
            if y == top:
                col = ELIXIR_L
            elif x > tank_r - 5:
                col = ELIXIR_D
            elif y > tank_b - 4:
                col = ELIXIR_D
            c.put(x, y, col)
    # Bulles
    rng = random.Random(5)
    for b in range(4):
        bx = rng.randint(tank_l + 3, tank_r - 3)
        by = tank_b - 2 - ((frame * 3 + b * 6) % max(1, tank_b - level - 2))
        if by > level + 1:
            c.put(bx, by, ELIXIR_L)
    # Reflet du verre et cerclages
    c.vline(tank_l + 2, tank_t + 2, tank_b - 2, (255, 255, 255, 150))
    c.vline(tank_l + 3, tank_t + 2, tank_t + 8, (255, 255, 255, 110))
    for y in (13, 27):
        c.rect(tank_l - 1, y, tank_r + 1, y + 1, METAL_M)
        c.hline(tank_l - 1, tank_r + 1, y, METAL_L)
    c.vline(tank_l, tank_t, tank_b, (110, 160, 190))
    c.vline(tank_r, tank_t, tank_b, (90, 130, 160))

    # Couvercle et valve
    c.rect(5, 4, 26, 7, METAL_M)
    c.hline(5, 26, 4, METAL_L)
    c.rect(12, 1, 19, 3, METAL_D)
    c.rect(14, 0, 17, 1, GOLD)
    c.put(15, 0, (255, 240, 170))

    if stage >= 1:
        c.crack(20, 15, 7, (255, 255, 255), seed=40)
        c.crack(11, 20, 5, (255, 255, 255), seed=41)
        drip_y = 22 + (frame * 2) % 12
        c.put(21, min(drip_y, 33), ELIXIR_L)
    if stage >= 2:
        c.blob(23, 21, 3, None, seed=42, erase=True)  # morceau de verre manquant
        for y in range(22, 34):
            if (y + frame) % 3:
                c.put(25 + (1 if y > 28 else 0), y, ELIXIR_M)
        c.crack(9, 10, 8, (255, 255, 255), seed=43)
    if stage >= 3:
        c.blob(13, 12, 4, None, seed=44, erase=True)
        c.blob(20, 28, 3, None, seed=45, erase=True)
        c.line(tank_l - 1, 27, tank_r + 1, 30, METAL_D)  # cerclage tordu
        for y in range(28, 40):
            c.put(18 + (y % 2), y, ELIXIR_M)

    c.outline()
    return c


# ============================================================================
# CANON (1 case, dépasse un peu : 28 x 18, pivot sous l'affût)
# ============================================================================
def draw_cannon(recoil=0, flash=False, glint=0, smoke=0):
    c = Canvas(28, 18)
    c.ellipse(12, 16, 9, 1.5, SHADOW)
    # Affût en bois
    c.polygon([(4 + recoil, 15), (19 + recoil, 15), (16 + recoil, 9), (6 + recoil, 9)], WOOD_M)
    c.hline(6 + recoil, 16 + recoil, 9, WOOD_L)
    c.hline(4 + recoil, 19 + recoil, 15, WOOD_D)
    # Tube
    bx = 5 + recoil
    c.rect(bx, 5, bx + 15, 10, METAL_M)
    c.hline(bx, bx + 15, 6, METAL_L)
    c.hline(bx, bx + 15, 10, METAL_D)
    c.rect(bx + 14, 4, bx + 16, 11, METAL_D)
    c.vline(bx + 15, 4, 11, METAL_M)
    c.circle(bx - 1, 7.5, 2, METAL_D)
    c.rect(bx + 4, 5, bx + 5, 10, GOLD_D)
    c.put(bx + 3 + glint * 6, 6, (240, 244, 255))
    # Roue
    wx = 9 + recoil
    c.circle(wx, 13, 3.6, WOOD_D)
    c.circle(wx, 13, 2.4, WOOD_M)
    c.line(wx - 2, 13, wx + 2, 13, WOOD_D)
    c.line(wx, 11, wx, 15, WOOD_D)
    c.put(wx, 13, METAL_L)
    c.outline()
    if flash:
        tip = bx + 17
        c.polygon([(tip, 7.5), (tip + 6, 3), (tip + 4, 7.5), (tip + 7, 12)], FIRE[1])
        c.polygon([(tip, 7.5), (tip + 4, 5), (tip + 3, 7.5), (tip + 4, 10)], FIRE[0])
    if smoke:
        for i in range(3):
            c.circle(bx + 19 + i * 2 + smoke, 7 - i * 1.5 - smoke, 1.5 + smoke * 0.6, (220, 220, 220, 170 - smoke * 50))
    return c


# ============================================================================
# BOMBE (1 case : 16 x 16)
# ============================================================================
def draw_bomb(frame, armed):
    c = Canvas(16, 16)
    c.ellipse(8, 14, 5.5, 1.5, SHADOW)
    body = (46, 46, 58)
    if armed and frame % 2 == 0:
        body = (150, 40, 40)
    c.circle(8, 9, 5, body)
    c.circle(9, 10, 4, mix(body, (0, 0, 0), 0.35))
    c.circle(7.5, 8.5, 3.3, body)
    c.put(6, 7, (210, 210, 230))
    if frame % 2 or armed:
        c.put(7, 6, (170, 170, 190))
    c.rect(7, 3, 9, 4, METAL_M)
    c.hline(7, 9, 3, METAL_L)
    length = 3 if not armed else max(1, 3 - frame // 2)
    fuse = [(8, 2), (9, 1), (10, 1), (11, 0)][:length + 1]
    for (x, y) in fuse:
        c.put(x, y, (200, 170, 120))
    c.outline()
    tx, ty = fuse[-1]
    if armed:
        sparks = [((0, 0), FIRE[0]), ((1, -1), FIRE[1]), ((-1, -1), FIRE[1]), ((1, 1), FIRE[2]), ((2, 0), FIRE[1]),
                  ((0, -2), FIRE[0]), ((-2, 0), FIRE[2])]
        for i, ((dx, dy), col) in enumerate(sparks):
            if (i + frame) % 2 == 0 or i == 0:
                c.put(tx + dx, ty + dy + 1, col)
    else:
        c.put(tx, ty, FIRE[2] if frame % 2 else FIRE[3])
    return c


def draw_explosion(frame, total=9):
    c = Canvas(48, 48)
    t = frame / (total - 1)
    rng = random.Random(77 + frame)
    cx = cy = 24
    if frame == 0:
        c.circle(cx, cy, 8, (255, 255, 230))
        c.circle(cx, cy, 5, (255, 255, 255))
        return c
    r = 8 + 14 * min(1.0, t * 2.2)
    smoke = (110, 104, 100)
    for y in range(48):
        for x in range(48):
            d = math.hypot(x - cx, y - cy)
            ang = math.atan2(y - cy, x - cx)
            edge = r * (0.82 + 0.18 * math.sin(ang * 5 + frame * 1.7))
            if d > edge:
                continue
            k = d / max(edge, 1)
            if t < 0.45:
                col = FIRE[0] if k < 0.35 else FIRE[1] if k < 0.65 else FIRE[2] if k < 0.88 else FIRE[3]
            elif t < 0.7:
                col = FIRE[1] if k < 0.3 else FIRE[2] if k < 0.6 else FIRE[3] if k < 0.8 else smoke
            else:
                if rng.random() < (t - 0.6) * 1.6:
                    continue
                col = mix(smoke, (60, 56, 58), k)
                col = rgba(col, int(255 * (1.15 - t)))
            c.put(x, y, col)
    return c


def draw_scorch():
    c = Canvas(32, 20)
    c.blob(16, 10, 9, (30, 24, 22, 150), seed=5, jag=0.3)
    c.blob(16, 10, 6, (20, 16, 16, 170), seed=6, jag=0.3)
    rng = random.Random(9)
    for _ in range(14):
        a = rng.random() * math.pi * 2
        d = 9 + rng.random() * 5
        c.put(16 + math.cos(a) * d, 10 + math.sin(a) * d * 0.6, (30, 24, 22, 110))
    return c


def draw_puff(frame, total=5):
    c = Canvas(12, 12)
    t = frame / (total - 1)
    r = 2 + t * 3.5
    a = int(230 * (1 - t * 0.85))
    c.blob(6, 6.5 - t, r, (245, 245, 245, a), seed=frame + 3, jag=0.25)
    c.blob(5, 5.5 - t, r * 0.6, (255, 255, 255, a), seed=frame + 9, jag=0.2)
    return c


# ============================================================================
# REMPART (1 case : 16 x 16)
# ============================================================================
def draw_wall(stage):
    c = Canvas(16, 16)
    # Dessus
    c.rect(0, 0, 15, 4, STONE_L)
    c.hline(0, 15, 0, (206, 200, 188))
    rng = random.Random(2)
    for _ in range(6):
        c.put(rng.randint(1, 14), rng.randint(1, 3), STONE_M)
    # Face avant en briques
    c.rect(0, 5, 15, 15, STONE_M)
    for row, y in enumerate((5, 8, 11, 14)):
        c.hline(0, 15, y, STONE_D)
        off = 0 if row % 2 else 4
        for x in range(off, 16, 8):
            c.vline(x, y + 1, min(15, y + 2), STONE_D)
        for x in range(off + 1, 16, 8):
            c.put(x, y + 1, STONE_L)
    c.hline(0, 15, 15, STONE_DD)
    if stage >= 1:
        c.crack(6, 1, 8, STONE_DD, seed=61)
        c.crack(12, 6, 5, STONE_DD, seed=62)
        c.erase(15, 0)
        c.erase(14, 0)
    if stage >= 2:
        c.crack(3, 4, 9, STONE_DD, seed=63)
        c.blob(13, 2, 2.5, None, seed=64, erase=True)
        c.rect(9, 9, 11, 10, INTERIOR)
        c.blob(2, 12, 1.5, INTERIOR, seed=65)
    c.outline()
    return c


# ============================================================================
# UNITÉS (28 x 24, le personnage regarde à droite, pieds vers la ligne 22)
# ============================================================================
SKIN, SKIN_D = (242, 198, 150), (210, 158, 114)
HOOD_L, HOOD_M, HOOD_D = (110, 186, 80), (72, 146, 58), (46, 102, 44)
LEATHER, LEATHER_D = (140, 92, 56), (96, 60, 38)
ARMOR_L, ARMOR_M, ARMOR_D = (214, 220, 232), (160, 168, 186), (104, 110, 130)
CAPE, CAPE_D = (66, 98, 206), (40, 62, 150)
OX, OY = 6, 3  # décalage du personnage dans la cellule


def legs(c, phase, bob, pants, boots):
    # phase : 0 = pied avant devant, 1 = joints, 2 = pied arrière devant, 3 = joints
    stride = [(-2, 2), (-1, 1), (2, -2), (1, -1)][phase]
    for i, (lx, s) in enumerate(((7, stride[0]), (10, stride[1]))):
        x = OX + lx + s
        c.rect(x, OY + 15 + bob, x + 1, OY + 17, pants)
        c.rect(x, OY + 18, x + 2, OY + 19, boots)


def draw_archer(phase=1, bob=0, pose="idle", lean=0):
    c = Canvas(28, 24)
    c.ellipse(OX + 9, OY + 19.5, 5, 1.2, SHADOW)
    legs(c, phase, bob, LEATHER, LEATHER_D)
    y0 = OY + bob
    x0 = OX + lean
    # Carquois
    c.rect(x0 + 3, y0 + 8, x0 + 5, y0 + 14, LEATHER)
    c.put(x0 + 3, y0 + 6, (240, 240, 240))
    c.put(x0 + 4, y0 + 7, (230, 70, 60))
    c.put(x0 + 5, y0 + 6, (240, 240, 240))
    # Tunique
    c.rect(x0 + 6, y0 + 9, x0 + 12, y0 + 14, HOOD_M)
    c.rect(x0 + 6, y0 + 9, x0 + 7, y0 + 14, HOOD_D)
    c.hline(x0 + 6, x0 + 12, y0 + 13, LEATHER_D)
    c.put(x0 + 10, y0 + 13, GOLD)
    # Tête + capuche
    c.rect(x0 + 8, y0 + 4, x0 + 12, y0 + 8, SKIN)
    c.rect(x0 + 7, y0 + 2, x0 + 12, y0 + 4, HOOD_M)
    c.rect(x0 + 6, y0 + 3, x0 + 8, y0 + 8, HOOD_D)
    c.put(x0 + 5, y0 + 4, HOOD_D)
    c.hline(x0 + 8, x0 + 11, y0 + 2, HOOD_L)
    c.put(x0 + 11, y0 + 5, (40, 30, 30))
    c.put(x0 + 12, y0 + 7, SKIN_D)
    # Bras + arc
    hand = {"idle": (13, 11), "raise": (14, 9), "draw": (15, 9), "release": (15, 9)}[pose]
    hx, hy = x0 + hand[0], y0 + hand[1]
    c.line(x0 + 11, y0 + 10, hx, hy, HOOD_D)
    c.put(hx, hy, SKIN)
    top, bottom = (hx + 1, hy - 6), (hx + 1, hy + 6)
    c.polyline([top, (hx + 3, hy - 3), (hx + 3, hy + 3), bottom], WOOD_L)
    if pose == "draw":
        c.line(top[0], top[1], x0 + 10, hy, (230, 230, 230))
        c.line(x0 + 10, hy, bottom[0], bottom[1], (230, 230, 230))
        c.line(x0 + 10, hy, hx + 5, hy, WOOD_D)
        c.put(hx + 6, hy, METAL_L)
        c.put(x0 + 10, hy, SKIN)
    else:
        c.line(top[0], top[1], bottom[0], bottom[1], (230, 230, 230))
    if pose == "release":
        c.put(hx + 5, hy - 1, (255, 255, 255))
        c.put(hx + 6, hy + 1, (255, 255, 255))
    c.outline()
    return c


def draw_paladin(phase=1, bob=0, pose="idle", lean=0):
    c = Canvas(28, 24)
    c.ellipse(OX + 9, OY + 19.5, 5.5, 1.2, SHADOW)
    y0 = OY + bob
    x0 = OX + lean
    # Cape (flotte en marchant)
    flutter = [0, 1, 0, -1][phase]
    c.polygon([(x0 + 7, y0 + 8), (x0 + 4 - flutter, y0 + 18), (x0 + 8, y0 + 18)], CAPE_D)
    legs(c, phase, bob, ARMOR_D, (60, 60, 74))
    # Armure
    c.rect(x0 + 6, y0 + 8, x0 + 12, y0 + 14, ARMOR_M)
    c.rect(x0 + 7, y0 + 9, x0 + 9, y0 + 11, ARMOR_L)
    c.hline(x0 + 6, x0 + 12, y0 + 14, ARMOR_D)
    c.hline(x0 + 6, x0 + 12, y0 + 12, LEATHER_D)
    # Casque + plumet
    c.rect(x0 + 7, y0 + 2, x0 + 12, y0 + 7, ARMOR_M)
    c.rect(x0 + 7, y0 + 2, x0 + 9, y0 + 4, ARMOR_L)
    c.hline(x0 + 9, x0 + 12, y0 + 5, (30, 30, 40))
    c.put(x0 + 12, y0 + 6, ARMOR_D)
    c.polyline([(x0 + 9, y0 + 1), (x0 + 7, y0 + 0), (x0 + 5, y0 + 1), (x0 + 4, y0 + 3)], CAPE)
    c.put(x0 + 10, y0 + 1, CAPE)
    # Épée
    hand = {"idle": (13, 12), "raise": (12, 6), "swing": (14, 9), "slash": (14, 12)}[pose]
    tip = {"idle": (16, 4), "raise": (16, -2), "swing": (21, 7), "slash": (21, 17)}[pose]
    hx, hy = x0 + hand[0], y0 + hand[1]
    tx, ty = x0 + tip[0], y0 + tip[1]
    c.line(x0 + 11, y0 + 9, hx, hy, ARMOR_D)
    c.line(hx, hy, tx, ty, (236, 240, 248))
    dx, dy = tx - hx, ty - hy
    n = max(1.0, math.hypot(dx, dy))
    c.line(hx - dy / n * 1.5, hy + dx / n * 1.5, hx + dy / n * 1.5, hy - dx / n * 1.5, GOLD)
    c.put(hx, hy, GOLD_D)
    # Bouclier
    c.polygon([(x0 + 4, y0 + 9), (x0 + 9, y0 + 9), (x0 + 9, y0 + 13), (x0 + 6.5, y0 + 16), (x0 + 4, y0 + 13)], CAPE)
    c.vline(x0 + 6, y0 + 10, y0 + 14, GOLD)
    c.hline(x0 + 5, x0 + 8, y0 + 11, GOLD)
    c.outline()
    if pose == "slash":
        for i in range(6):
            a = -0.9 + i * 0.32
            c.put(hx + math.cos(a) * 8, hy + math.sin(a) * 8, (255, 255, 255, 200))
    return c


def rotated(canvas, angle, pivot):
    """Rotation (chute vers l'arrière) puis recalage : le corps repose en bas de la cellule."""
    from PIL import Image
    im = canvas.im.rotate(angle, resample=Image.NEAREST, center=pivot, expand=True)
    bbox = im.getbbox()
    out = Canvas(canvas.w, canvas.h)
    if not bbox:
        return out
    part = im.crop(bbox)
    x = int(pivot[0] - part.width / 2) if angle < 60 else max(0, int(pivot[0] - part.width + 4))
    y = canvas.h - 2 - part.height
    out.im.paste(part, (min(max(0, x), canvas.w - part.width), max(0, y)), part)
    out.px = out.im.load()
    return out


def unit_sheet(name, draw, attack_poses):
    sheet = Sheet(name, 28, 24, (0.5, 0.375))
    sheet.add("idle", [draw(1, 0), draw(1, 1)])
    sheet.add("walk", [draw(p, [0, 1, 0, 1][p]) for p in range(4)])
    sheet.add("attack", [draw(1, 0, pose=p, lean=l) for p, l in attack_poses])
    hit = draw(1, 0, lean=-1)
    hit.tint((255, 80, 80), 0.45)
    sheet.add("hit", [hit, draw(1, 0, lean=-1)])
    feet = (OX + 9, OY + 19)
    base = draw(1, 0, lean=-1)
    fall1 = rotated(draw(1, 1), 25, feet)
    fall2 = rotated(draw(1, 1), 60, feet)
    lying = rotated(draw(1, 1), 90, feet)
    faded = rotated(draw(1, 1), 90, feet)
    faded.tint((60, 60, 70), 0.4)
    sheet.add("death", [base, fall1, fall2, lying, faded])
    return sheet


def draw_arrow():
    c = Canvas(12, 5)
    c.hline(2, 9, 2, WOOD_L)
    c.polygon([(9, 0.5), (11.5, 2), (9, 3.5)], METAL_L)
    c.put(1, 1, (240, 240, 240))
    c.put(0, 1, (230, 70, 60))
    c.put(1, 3, (240, 240, 240))
    c.put(0, 3, (230, 70, 60))
    return c


# ============================================================================
def build_all():
    sheets = []

    s = Sheet("Maison", 64, 90, (0.5, 0.0))
    for stage in range(4):
        s.add(f"stage{stage}", [draw_house(stage, f) for f in range(4)])
    s.add("rubble", [draw_rubble(64, 90, 3, [STONE_M, STONE_D, WOOD_M, WOOD_D, ROOF_M, ROOF_D, PLASTER_M])])
    sheets.append(s)

    s = Sheet("Elixir", 32, 44, (0.5, 0.0))
    for stage in range(4):
        s.add(f"stage{stage}", [draw_elixir(stage, f) for f in range(6)])
    s.add("rubble", [draw_rubble(32, 44, 4, [WOOD_M, WOOD_D, METAL_M, ELIXIR_M, ELIXIR_D, GLASS])])
    sheets.append(s)

    s = Sheet("Canon", 28, 18, (12 / 28, 0.0))
    s.add("idle", [draw_cannon(glint=0), draw_cannon(glint=1)])
    s.add("fire", [draw_cannon(-3, flash=True), draw_cannon(-3, smoke=1), draw_cannon(-2, smoke=2),
                   draw_cannon(-1), draw_cannon(0)])
    sheets.append(s)

    s = Sheet("Bombe", 16, 16, (0.5, 0.0))
    s.add("idle", [draw_bomb(f, False) for f in range(4)])
    s.add("armed", [draw_bomb(f, True) for f in range(4)])
    sheets.append(s)

    s = Sheet("Rempart", 16, 16, (0.5, 0.0))
    for stage in range(3):
        s.add(f"stage{stage}", [draw_wall(stage)])
    sheets.append(s)

    s = Sheet("Effects", 48, 48, (0.5, 0.5))
    s.add("explosion", [draw_explosion(f) for f in range(9)])
    sheets.append(s)
    s = Sheet("Scorch", 32, 20, (0.5, 0.5))
    s.add("scorch", [draw_scorch()])
    sheets.append(s)
    s = Sheet("Puff", 12, 12, (0.5, 0.5))
    s.add("puff", [draw_puff(f) for f in range(5)])
    sheets.append(s)

    sheets.append(unit_sheet("Archer", draw_archer,
                             [("raise", 0), ("draw", -1), ("release", 0), ("idle", 0)]))
    sheets.append(unit_sheet("Paladin", draw_paladin,
                             [("raise", -1), ("swing", 1), ("slash", 1), ("idle", 0)]))

    s = Sheet("Arrow", 12, 5, (0.5, 0.5))
    s.add("arrow", [draw_arrow()])
    sheets.append(s)

    for sheet in sheets:
        sheet.save(OUT_DIR)
        print("ok", sheet.name)


if __name__ == "__main__":
    build_all()
