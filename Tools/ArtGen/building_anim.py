# -*- coding: utf-8 -*-
"""
Planches d'animation des bâtiments, à partir des dessins de buildings.py.

Pour chaque bâtiment : une planche Assets/Sprites/Buildings/Anim/<Nom>.png et sa description <Nom>.json
(rectangles des images avec l'origine en bas à gauche, nombre d'images, bouches des tourelles en pixels depuis
le haut à gauche, couleur des débris), lues par l'éditeur (BuildingAnimationTool).
  - idle_s<état>_f<image> : animation de repos (drapeaux, flammes, fumées, lueurs...) pour chaque état :
      s0 = bon état (75 % des PV ou plus), s1 = abîmé (25 à 75 %), s2 = sur le point de s'effondrer (moins de 25 %) ;
    les fissures, trous, éclats et la suie sont les mêmes d'une image à l'autre ;
  - rubble : ruine opaque (pan de mur effondré et tas de gravats) ;
  - attack_s<état>_f<image> : herse de l'Arène qui se lève, brasero qui s'embrase ;
  - turret_s<état>_v<variante>_d<direction> : tourelle du Canon, du Mortier et de la Baliste dans 16 directions
    (direction k = k x 22,5 degrés, 0 = droite, sens trigonométrique) ; variante 1 = après le tir (rechargement).
Les pièges (Bombe, Brasero) n'ont qu'un état et pas de ruine : ils ne sont pas ciblables.
Effets communs : Assets/Sprites/Effects/BuildingEffects.png (+ .json), 32 px par image.

Usage : python Tools/ArtGen/building_anim.py [Nom ...]
"""
import json
import math
import os
import random
import sys
import zlib

from PIL import Image

import buildings as B
from pixelart import Canvas

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
ANIM_DIR = os.path.join(ROOT, "Assets", "Sprites", "Buildings", "Anim")
FX_DIR = os.path.join(ROOT, "Assets", "Sprites", "Effects")
PAD = 2
DIRECTIONS = 16
BLACK = (0, 0, 0, 255)
INTERIOR = [(22, 16, 22), (36, 26, 32), (52, 38, 44)]


def frames_of(make, count, **params):
    """Images de repos : la phase T parcourt la boucle ; params fixe GATE / FLARE."""
    out = []
    for f in range(count):
        B.T = f / count
        B.GATE = params.get("gate", 0.0)
        B.FLARE = params.get("flare", 0.0)
        out.append(make().image(1))
    B.T = B.GATE = B.FLARE = 0.0
    return out


def finished(cv, shadow=None):
    return B.finish(cv, shadow).image(1)


# ---------------------------------------------------------------- dégâts
def stable_mask(images):
    """Pixels opaques dans toutes les images, hors contour noir : là où l'on peut fissurer."""
    w, h = images[0].size
    data = [im.load() for im in images]
    mask = set()
    for y in range(h):
        for x in range(w):
            ok = True
            for px in data:
                c = px[x, y]
                if c[3] != 255 or c[:3] == (0, 0, 0):
                    ok = False
                    break
            if ok:
                mask.add((x, y))
    return mask


def damage_ops(mask, size, level, seed, chips=True):
    """Liste d'opérations (mêmes pour toutes les images) : fissures, suie, trous, éclats du haut."""
    rnd = random.Random(seed * 31 + level)
    w, h = size
    ops = {}
    if not mask:
        return ops
    pts = sorted(mask)
    area = len(pts)
    scale = max(1.0, math.sqrt(area) / 40.0)

    # Suie : taches assombries.
    for _ in range(3 if level == 1 else 6):
        cx, cy = rnd.choice(pts)
        r = rnd.uniform(5, 9 if level == 1 else 13) * scale * 0.8
        for y in range(int(cy - r), int(cy + r) + 1):
            for x in range(int(cx - r), int(cx + r) + 1):
                d = math.hypot(x - cx, y - cy) / r
                if d < 1 and (x, y) in mask and rnd.random() < 0.85 - d * 0.4:
                    ops[(x, y)] = ("mul", 0.66 if level == 1 else 0.5)

    # Trous : maçonnerie arrachée, bord déchiqueté, intérieur sombre et un bout de poutre.
    side = math.sqrt(area)
    if level >= 2:
        for _ in range(max(1, int(area / 14000) + 1)):
            cx, cy = rnd.choice(pts)
            r = rnd.uniform(0.06, 0.085) * side + 2
            n = rnd.randint(5, 7)
            radii = [r * rnd.uniform(0.5, 1.2) for _ in range(n)]

            def rad(a, radii=radii, n=n):
                k = (a % (2 * math.pi)) / (2 * math.pi) * n
                i = int(k)
                return radii[i % n] * (1 - (k - i)) + radii[(i + 1) % n] * (k - i)
            for y in range(int(cy - r * 1.2) - 1, int(cy + r * 1.2) + 2):
                for x in range(int(cx - r * 1.2) - 1, int(cx + r * 1.2) + 2):
                    if (x, y) not in mask:
                        continue
                    a = math.atan2(y - cy, x - cx)
                    d = math.hypot(x - cx, (y - cy) * 1.15) / rad(a)
                    if d < 0.8:
                        ops[(x, y)] = ("set", INTERIOR[0 if y < cy - r * 0.2 else 1 if d < 0.55 else 2])
                    elif d < 1.0:
                        ops[(x, y)] = ("set", (0, 0, 0))
            for i in range(int(r * 1.4)):                    # poutre cassée en travers
                x, y = int(cx - r * 0.7 + i), int(cy + r * 0.1 - i * 0.35)
                if (x, y) in ops and ops[(x, y)][0] == "set" and ops[(x, y)][1] != (0, 0, 0):
                    ops[(x, y)] = ("set", (92, 58, 34))
                    if (x, y + 1) in mask:
                        ops[(x, y + 1)] = ("set", (54, 32, 20))

    # Fissures en éclair : quelques segments droits qui partent vers le bas, parfois une branche.
    def crack(x, y, segments, width, angle):
        for _ in range(segments):
            ln = rnd.uniform(3, 7) * scale ** 0.6
            angle += rnd.uniform(-0.6, 0.6)
            angle = max(0.35, min(math.pi - 0.35, angle))
            for i in range(int(ln) + 1):
                px_, py_ = int(round(x + math.cos(angle) * i)), int(round(y + math.sin(angle) * i))
                for w_ in range(width):
                    if (px_ + w_, py_) in mask:
                        ops[(px_ + w_, py_)] = ("set", (20, 14, 22) if w_ == 0 else (44, 32, 40))
                if (px_ + width, py_) in mask and (px_ + width, py_) not in ops:
                    ops[(px_ + width, py_)] = ("mul", 1.25)
            x, y = x + math.cos(angle) * ln, y + math.sin(angle) * ln
            if width > 1 and rnd.random() < 0.3:
                crack(x, y, 1, 2, angle + rnd.choice((-0.9, 0.9)))

    for _ in range(int(area / (1800 if level == 1 else 1200)) + 2):
        x, y = rnd.choice(pts)
        crack(x, y, rnd.randint(3, 5) if level == 1 else rnd.randint(4, 7), 2, math.pi / 2 + rnd.uniform(-0.7, 0.7))

    # Éclats : encoches dans le haut de la silhouette.
    if not chips:
        return ops
    tops = {}
    for (x, y) in pts:
        if x not in tops or y < tops[x]:
            tops[x] = y
    # Seulement là où le haut est celui du corps du bâtiment (ni mât, ni cheminée, ni flèche).
    ordered = sorted(tops.values())
    body_top = ordered[len(ordered) // 2]
    cols = sorted(x for x in tops if tops[x] >= body_top - 3) or sorted(tops)
    if level >= 2:                                       # un pan du haut s'est effondré
        x0 = rnd.choice(cols[len(cols) // 5: -len(cols) // 5 or None] or cols)
        depth = int(0.10 * side) + 3
        half = int(0.08 * side) + 3
        for x in range(x0 - half, x0 + half + 1):
            if x not in tops or tops[x] < body_top - 3:
                continue
            dd = int(depth * (1 - (abs(x - x0) / (half + 1)) ** 1.5)) + rnd.randint(-1, 1)
            for y in range(tops[x] - 2, tops[x] + dd):
                ops[(x, y)] = ("clear",)
    for _ in range(3 if level == 1 else 8):
        x0 = rnd.choice(cols)
        depth = rnd.randint(2, 4) if level == 1 else rnd.randint(3, 9)
        half = rnd.randint(2, 4) + (2 if level >= 2 else 0)
        for x in range(x0 - half, x0 + half + 1):
            if x not in tops or tops[x] < body_top - 3:
                continue
            dd = int(depth * (1 - abs(x - x0) / (half + 1)))
            for y in range(tops[x] - 2, tops[x] + dd):
                ops[(x, y)] = ("clear",)
    return ops


def apply_ops(img, ops):
    out = img.copy()
    px = out.load()
    w, h = out.size
    cleared = []
    for (x, y), op in ops.items():
        if not (0 <= x < w and 0 <= y < h):
            continue
        c = px[x, y]
        if op[0] == "set":
            if c[3] == 255:
                px[x, y] = op[1] + (255,)
        elif op[0] == "mul":
            if c[3] == 255:
                f = op[1]
                px[x, y] = (min(255, int(c[0] * f)), min(255, int(c[1] * f)), min(255, int(c[2] * f)), 255)
        elif op[0] == "clear":
            if c[3] > 0:
                px[x, y] = (0, 0, 0, 0)
                cleared.append((x, y))
    # Nouveau contour noir le long des éclats.
    for (x, y) in cleared:
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < w and 0 <= ny < h and px[nx, ny][3] == 255 and (nx, ny) not in ops:
                px[nx, ny] = BLACK
    return out


def damaged_sets(images, seed):
    """[bon état, abîmé, critique] pour une liste d'images (mêmes dégâts sur chaque image)."""
    mask = stable_mask(images)
    out = [images]
    for level in (1, 2):
        ops = damage_ops(mask, images[0].size, level, seed)
        if level == 2:                                   # le niveau 2 garde les dégâts du niveau 1
            base = damage_ops(mask, images[0].size, 1, seed)
            base.update(ops)
            ops = base
        out.append([apply_ops(im, ops) for im in images])
    return out


# ---------------------------------------------------------------- ruine
def palette_of(img):
    colors = []
    px = img.load()
    w, h = img.size
    for y in range(0, h, 2):
        for x in range(0, w, 2):
            c = px[x, y]
            if c[3] == 255 and c[:3] != (0, 0, 0) and sum(c[:3]) > 90:
                colors.append(c[:3])
    return colors or [(120, 120, 130)]


def shade(c, f):
    return (max(0, min(255, int(c[0] * f))), max(0, min(255, int(c[1] * f))), max(0, min(255, int(c[2] * f))))


def rubble(img, seed, wooden=False):
    """Ruine opaque : bas des murs aux bords déchiquetés, tas de gravats, poutres calcinées."""
    rnd = random.Random(seed)
    w, h = img.size
    src = img.load()
    opaque = [(x, y) for y in range(h) for x in range(w) if src[x, y][3] == 255]
    if not opaque:
        return img.copy()
    left = min(p[0] for p in opaque)
    right = max(p[0] for p in opaque)
    top = min(p[1] for p in opaque)
    bottom = max(p[1] for p in opaque)
    bw, bh = right - left + 1, bottom - top + 1
    colors = palette_of(img)
    cv = Canvas(w, h)
    # Pan de mur restant : le bas du bâtiment, coupé en dents de scie.
    keep = []
    for x in range(left, right + 1):
        n = math.sin(x * 0.21 + seed) * 0.5 + math.sin(x * 0.07 + seed * 2) * 0.5
        keep.append(bottom - bh * (0.30 + 0.13 * n) - (rnd.randint(0, 4) if rnd.random() < 0.35 else 0))
    for x in range(left, right + 1):
        cut = keep[x - left]
        for y in range(int(cut), bottom + 1):
            c = src[x, y]
            if c[3] == 255:
                dark = 0.78 - 0.18 * ((bottom - y) / max(1, bh * 0.3))
                cv.set(x, y, shade(c[:3], dark) if c[:3] != (0, 0, 0) else (0, 0, 0))
    # Tas de gravats : pierres de la couleur du bâtiment, des plus lointaines aux plus proches.
    s = max(1.0, w / 64.0)
    cx = (left + right) / 2
    stones = []
    for _ in range(int(110 * s * s ** 0.3)):
        x = rnd.uniform(left + bw * 0.03, right - bw * 0.03)
        u = (x - cx) / (bw / 2)
        height = bh * 0.24 * max(0.0, 1 - u * u) ** 0.5 + 3 * s
        y = bottom - rnd.uniform(0, height)
        stones.append((y, x))
    stones.sort()
    for (y, x) in stones:
        r = rnd.uniform(2.0, 4.8) * s ** 0.8
        col = rnd.choice(colors)
        grey = sum(col) // 3
        col = tuple(int(c * 0.6 + grey * 0.4) for c in col)          # gravats un peu ternis
        n = rnd.randint(5, 7)
        poly = [(x + math.cos(a) * r * rnd.uniform(0.7, 1.15), y + math.sin(a) * r * 0.75 * rnd.uniform(0.7, 1.15))
                for a in [i * 2 * math.pi / n + rnd.uniform(-0.3, 0.3) for i in range(n)]]
        big = [(x + (px - x) * 1.25 + 0.4, y + (py - y) * 1.3 + 0.4) for (px, py) in poly]
        cv.polygon(big, (0, 0, 0))
        cv.polygon(poly, lambda px, py, col=col, x=x, y=y: shade(col, 1.15 if (px - x) + (py - y) < 0 else 0.8))
    # Poutres calcinées.
    for _ in range(int((4 if wooden else 2) * s)):
        x0 = rnd.uniform(left + bw * 0.15, right - bw * 0.15)
        y0 = bottom - rnd.uniform(bh * 0.04, bh * 0.16)
        ang = rnd.uniform(-0.6, 0.6) + (math.pi if rnd.random() < 0.5 else 0)
        ln = rnd.uniform(8, 16) * s
        for i in range(int(ln)):
            x, y = x0 + math.cos(ang) * i, y0 + math.sin(ang) * i * 0.5
            cv.fill(x, y - 1, x + 1, y + 1, (0, 0, 0))
            cv.set(x, y, (46, 30, 22) if i % 5 else (180, 70, 30))
    # Contour, ombre portée.
    cv.outline(BLACK)
    out = cv.image(1)
    px = out.load()
    for y in range(h):
        for x in range(w):
            nx, ny = (x - cx) / (bw * 0.5), (y - bottom) / max(3, bh * 0.05)
            if nx * nx + ny * ny <= 1 and px[x, y][3] == 0:
                px[x, y] = (8, 22, 8, 70)
    return out


# ---------------------------------------------------------------- tourelles
def turret_frames(make, variants):
    """[variante][direction] -> (image, bouche) ; la tourelle reçoit son contour extérieur."""
    out = []
    for v in range(variants):
        row = []
        for k in range(DIRECTIONS):
            cv, mouth = make(k * 360.0 / DIRECTIONS, loaded=(v == 0))
            row.append((B.finish(cv).image(1), mouth))
        out.append(row)
    return out


# ---------------------------------------------------------------- planche
def pack(cells, cell_size, cols):
    """cells : liste (nom, image). Rend la planche et les rectangles Unity (origine en bas à gauche)."""
    cw, ch = cell_size
    rows = (len(cells) + cols - 1) // cols
    sw, sh = cols * (cw + PAD * 2), rows * (ch + PAD * 2)
    sheet = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
    rects = {}
    for i, (name, im) in enumerate(cells):
        cx, cy = (i % cols) * (cw + PAD * 2) + PAD, (i // cols) * (ch + PAD * 2) + PAD
        sheet.paste(im, (cx, cy))
        rects[name] = {"name": name, "x": cx, "y": sh - cy - ch, "w": cw, "h": ch}
    return sheet, rects


def export(name, cells, cell_size, meta, cols):
    os.makedirs(ANIM_DIR, exist_ok=True)
    sheet, rects = pack(cells, cell_size, cols)
    sheet.save(os.path.join(ANIM_DIR, name + ".png"))
    meta = dict(meta)
    meta.update({"name": name, "cell": list(cell_size), "sprites": list(rects.values())})
    cols_ = palette_of(cells[0][1])                     # couleur moyenne : teinte des débris
    meta["debris"] = [round(sum(c[i] for c in cols_) / len(cols_) / 255.0, 3) for i in range(3)]
    with open(os.path.join(ANIM_DIR, name + ".json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)
    print(f"{name} : {len(cells)} images, planche {sheet.size[0]}x{sheet.size[1]}")


def seed_of(name):
    return zlib.crc32(name.encode()) & 0xFFFF


# Bâtiments ordinaires : (fonction, images de repos, en bois ?)
PLAIN = {
    "Maison": (B.maison, 6, True), "Banque": (B.banque, 6, False), "Ferme": (B.ferme, 6, True),
    "Chapiteau": (B.chapiteau, 6, True), "Laboratoire": (B.laboratoire, 6, False), "Atelier": (B.atelier, 6, False),
    "Dojo": (B.dojo, 6, True), "Chapelle": (B.chapelle, 6, False), "Rempart": (B.rempart, 1, False),
}
TRAPS = {"Bombe": (B.bombe, 4, None), "Brasero": (B.brasero, 6, ("flare", 4))}
TURRETS = {
    "Canon": (B.canon_base, 1, B.canon_turret, 1, None),
    "Mortier": (B.mortier_base, 6, B.mortier_turret, 2, (64, 104, 60, 6)),
    "Baliste": (B.baliste_base, 6, B.baliste_turret, 2, (64, 108, 58, 6)),
}


def build_plain(name):
    make, count, wooden = PLAIN[name]
    seed = seed_of(name)
    idle = frames_of(make, count)
    states = damaged_sets(idle, seed)
    cells = [(f"idle_s{s}_f{f}", im) for s in range(3) for f, im in enumerate(states[s])]
    cells.append(("rubble", rubble(idle[0], seed, wooden)))
    export(name, cells, idle[0].size, {"idle": count, "states": 3, "attack": 0, "turretDirs": 0}, cols=min(8, len(cells)))


def build_arene():
    seed = seed_of("Arene")
    idle = frames_of(B.arene, 6)
    gates = [frames_of(B.arene, 1, gate=g)[0] for g in (0.35, 0.7, 1.0)]
    mask_imgs = idle + gates
    mask = stable_mask(mask_imgs)
    cells = []
    sets_idle, sets_gate = [idle], [gates]
    for level in (1, 2):
        ops = damage_ops(mask, idle[0].size, 1, seed)
        if level == 2:
            ops.update(damage_ops(mask, idle[0].size, 2, seed))
        sets_idle.append([apply_ops(im, ops) for im in idle])
        sets_gate.append([apply_ops(im, ops) for im in gates])
    for s in range(3):
        cells += [(f"idle_s{s}_f{f}", im) for f, im in enumerate(sets_idle[s])]
    for s in range(3):
        cells += [(f"attack_s{s}_f{f}", im) for f, im in enumerate(sets_gate[s])]
    cells.append(("rubble", rubble(idle[0], seed)))
    export("Arene", cells, idle[0].size, {"idle": 6, "states": 3, "attack": 3, "turretDirs": 0}, cols=8)


def build_trap(name):
    make, count, attack = TRAPS[name]
    idle = frames_of(make, count)
    cells = [(f"idle_s0_f{f}", im) for f, im in enumerate(idle)]
    meta = {"idle": count, "states": 1, "attack": 0, "turretDirs": 0}
    if attack:
        key, n = attack
        flare = []
        for f in range(n):
            B.T = f / n
            B.FLARE = 1.0
            flare.append(make().image(1))
        B.T = B.FLARE = 0.0
        cells += [(f"attack_s0_f{f}", im) for f, im in enumerate(flare)]
        meta["attack"] = n
    export(name, cells, idle[0].size, meta, cols=min(8, len(cells)))


def build_turret(name):
    make_base, count, make_turret, variants, shadow = TURRETS[name]
    seed = seed_of(name)
    bases = []
    for f in range(count):
        B.T = f / count
        bases.append(finished(make_base(), shadow))
    B.T = 0.0
    turrets = turret_frames(make_turret, variants)
    base_sets = damaged_sets(bases, seed)
    cells = [(f"idle_s{s}_f{f}", im) for s in range(3) for f, im in enumerate(base_sets[s])]
    # Mêmes dégâts pour chaque direction d'une tourelle : on calcule les opérations direction par direction.
    for s in range(3):
        for v in range(variants):
            for k in range(DIRECTIONS):
                im = turrets[v][k][0]
                if s > 0:
                    mask = stable_mask([im])
                    ops = damage_ops(mask, im.size, 1, seed + k, chips=False)
                    if s == 2:
                        ops.update(damage_ops(mask, im.size, 2, seed + k, chips=False))
                    im = apply_ops(im, ops)
                cells.append((f"turret_s{s}_v{v}_d{k}", im))
    composite = bases[0].copy()
    default = int(round(B.AIM_DEFAULT / (360.0 / DIRECTIONS))) % DIRECTIONS
    composite.alpha_composite(turrets[0][default][0])
    cells.append(("rubble", rubble(composite, seed)))
    mouths = [{"x": round(m[0], 1), "y": round(m[1], 1)} for (_, m) in turrets[0]]
    export(name, cells, bases[0].size, {"idle": count, "states": 3, "attack": 0, "turretDirs": DIRECTIONS,
                                        "turretVariants": variants, "muzzle": mouths}, cols=DIRECTIONS)


# ---------------------------------------------------------------- effets
def fx_flash(f):
    cv = Canvas(32, 32)
    r = (6, 11, 14, 10)[f]
    rays = 8
    for y in range(32):
        for x in range(32):
            dx, dy = x + 0.5 - 16, y + 0.5 - 16
            d = math.hypot(dx, dy)
            a = math.atan2(dy, dx)
            reach = r * (0.55 + 0.45 * abs(math.cos(a * rays / 2 + f)))
            if d <= reach:
                k = d / reach
                cv.set(x, y, (255, 255, 240) if k < 0.4 else (255, 236, 150) if k < 0.75 else (255, 190, 90))
    if f == 3:
        for y in range(32):
            for x in range(32):
                c = cv.get(x, y)
                if c and (x + y) % 2:
                    cv.px[y][x] = None
    return cv.image(1)


def fx_smoke(f):
    cv = Canvas(32, 32)
    rnd = random.Random(7)
    grow = (0.55, 0.75, 0.92, 1.0)[f]
    for _ in range(6):
        ox, oy, r = rnd.uniform(-6, 6), rnd.uniform(-5, 5), rnd.uniform(4, 7)
        cv.ellipse(16 + ox * grow, 16 + oy * grow, r * grow, r * grow, None,
                   lambda nx, ny: (238, 238, 242) if nx + ny < -0.4 else (206, 206, 214) if nx + ny < 0.5 else (170, 170, 182))
    cv.outline((110, 110, 124, 255))
    im = cv.image(1)
    if f >= 2:
        px = im.load()
        for y in range(32):
            for x in range(32):
                c = px[x, y]
                if c[3] and (f == 3 and (x + y) % 2 == 0 or f == 2 and (x * 3 + y) % 7 == 0):
                    px[x, y] = (0, 0, 0, 0)
    return im


def fx_flame(f):
    cv = Canvas(32, 32)
    h = (14, 17, 13, 16)[f]
    lean = (-1.5, 1, 2, -2)[f]
    for y in range(32 - h - 4, 29):
        t = (y - (32 - h - 4)) / (h + 1)
        half = 6 * (max(0, t) ** 0.7) * (1.05 - 0.3 * t)
        cx = 16 + lean * (1 - t) ** 1.5
        for x in range(int(cx - half) - 1, int(cx + half) + 2):
            e = abs(x + 0.5 - cx) / max(0.6, half)
            if e <= 1:
                k = t - e * 0.6
                cv.set(x, y, (255, 246, 190) if k > 0.55 else (255, 180, 60) if k > 0.2 else (226, 84, 34))
    cv.outline((90, 24, 10, 255))
    return cv.image(1)


def fx_debris(f):
    cv = Canvas(32, 32)
    rnd = random.Random(f * 13 + 2)
    n = rnd.randint(5, 7)
    r = (4, 5, 3.5, 6)[f]
    poly = [(16 + math.cos(a) * r * rnd.uniform(0.6, 1.2), 16 + math.sin(a) * r * rnd.uniform(0.6, 1.2))
            for a in [i * 2 * math.pi / n for i in range(n)]]
    cv.polygon(poly, lambda x, y: (236, 236, 236) if (x - 16) + (y - 16) < 0 else (176, 176, 176))
    cv.outline(BLACK)
    return cv.image(1)


def fx_bolt():
    cv = Canvas(32, 32)
    for x in range(4, 25):
        cv.fill(x, 15, x, 16, B.GLOW[3] if x > 8 else B.GLOW[1])
    for x in range(4, 9):
        cv.set(x - 1, 13 + (x % 2), B.GLOW[1])
        cv.set(x - 1, 18 - (x % 2), B.GLOW[1])
    cv.polygon([(31, 15.5), (24, 11.5), (24, 19.5)], lambda x, y: B.GLOW[3] if y < 15.5 else B.GLOW[2])
    cv.outline((60, 10, 80, 255))
    return cv.image(1)


def fx_ring():
    cv = Canvas(32, 32)
    for y in range(32):
        for x in range(32):
            d = math.hypot(x + 0.5 - 16, y + 0.5 - 16)
            if 13.2 < d <= 15.6:
                cv.set(x, y, (255, 255, 255, 255 if d > 14 else 170))
    return cv.image(1)


def fx_spark():
    cv = Canvas(32, 32)
    for t in range(-6, 7):
        c = (255, 255, 255) if abs(t) < 3 else (230, 230, 255)
        cv.set(16 + t, 16, c)
        cv.set(16, 16 + t, c)
    for t in range(-2, 3):
        cv.set(16 + t, 16 + t, (255, 255, 255))
        cv.set(16 + t, 16 - t, (255, 255, 255))
    return cv.image(1)


def build_effects():
    os.makedirs(FX_DIR, exist_ok=True)
    cells = [(f"flash_{f}", fx_flash(f)) for f in range(4)]
    cells += [(f"smoke_{f}", fx_smoke(f)) for f in range(4)]
    cells += [(f"flame_{f}", fx_flame(f)) for f in range(4)]
    cells += [(f"debris_{f}", fx_debris(f)) for f in range(4)]
    cells += [("bolt", fx_bolt()), ("ring", fx_ring()), ("spark", fx_spark())]
    sheet, rects = pack(cells, (32, 32), 8)
    sheet.save(os.path.join(FX_DIR, "BuildingEffects.png"))
    with open(os.path.join(FX_DIR, "BuildingEffects.json"), "w", encoding="utf-8") as f:
        json.dump({"name": "BuildingEffects", "cell": [32, 32], "sprites": list(rects.values())}, f, indent=1)
    print(f"Effets : {len(cells)} images")


ALL = list(PLAIN) + ["Arene"] + list(TRAPS) + list(TURRETS)


def main():
    names = sys.argv[1:] or ALL + ["Effets"]
    for name in names:
        if name == "Effets":
            build_effects()
        elif name in PLAIN:
            build_plain(name)
        elif name == "Arene":
            build_arene()
        elif name in TRAPS:
            build_trap(name)
        elif name in TURRETS:
            build_turret(name)
        else:
            print("Inconnu :", name)


if __name__ == "__main__":
    main()
