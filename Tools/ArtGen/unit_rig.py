# -*- coding: utf-8 -*-
"""
Découpe l'image d'une unité en morceaux animables (bras, arme, bouclier, jambes, cape, corps) sans
retoucher le dessin : chaque pixel de l'image d'origine va dans exactement un morceau. Les zones que
le morceau découvre en bougeant (derrière un bras, sous un bouclier...) sont bouchées dans le corps
par une ombre sombre, invisible tant que le morceau est à sa place.

Sorties dans Assets/Sprites/Units/Rig/ :
  <Unité>Rig.png  : planche des morceaux
  <Unité>Rig.json : pour chaque morceau, son rôle, son rectangle, son pivot (articulation) et la
                    position de l'articulation par rapport au pivot de l'image d'origine (en pixels)
Usage : python Tools/ArtGen/unit_rig.py Paladin [--preview dossier]
"""
import json
import os
import sys

from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(__file__), "..", "..")
OUT_DIR = os.path.join(ROOT, "Assets", "Sprites", "Units", "Rig")
HOLE_DARKNESS = 0.38            # les trous du corps sont bouchés par le dessin d'origine assombri
BLOCK = 8                       # taille d'un « gros pixel » des unités, en pixels de l'image

# Morceaux dans l'ordre d'attribution (un pixel va au premier polygone qui le contient ; le reste
# va au corps). role : nom du rôle lu par UnitRig ; joint : articulation en pixels de l'image ;
# order : ordre d'affichage (plus grand = devant) ; holes : zones du corps à boucher sous ce morceau.
UNITS = {
    "Paladin": {
        "image": "Assets/Sprites/Units/Paladin.png",
        "parts": [
            # Épée et poing seulement : l'avant-bras reste sur le corps. Articulation = la poignée (la main).
            {"name": "Weapon", "role": "Weapon", "order": 6, "joint": (34, 198),
             "poly": [(0, 0), (118, 0), (118, 60), (75, 140), (62, 150), (62, 240), (40, 256), (0, 256)],
             "holes": []},
            {"name": "Shield", "role": "Shield", "order": 5, "joint": (252, 232),
             "poly": [(243, 180), (337, 180), (337, 345), (262, 345), (262, 335), (243, 335)],
             "holes": [[(240, 182), (266, 182), (266, 336), (240, 336)]]},
            {"name": "FrontLeg", "role": "FrontLeg", "order": 3, "joint": (160, 258),
             "poly": [(165, 238), (182, 250), (178, 300), (150, 305), (145, 335), (130, 370), (115, 403),
                      (40, 403), (40, 375), (78, 330), (85, 300), (110, 280)],
             "holes": [[(110, 236), (184, 236), (184, 300), (110, 300)]]},
            {"name": "BackLeg", "role": "BackLeg", "order": 1, "joint": (232, 286),
             "poly": [(218, 278), (245, 278), (245, 335), (262, 335), (305, 350), (312, 403), (212, 403),
                      (212, 330)],
             "holes": [[(214, 276), (246, 276), (246, 312), (214, 312)]]},
            {"name": "Cape", "role": "Cape", "order": 0, "joint": (132, 214),
             "poly": [(0, 240), (94, 232), (94, 200), (142, 198), (142, 240), (110, 280), (85, 300), (78, 330), (40, 375), (0, 375)],
             "holes": []},
        ],
        "body": {"name": "Body", "role": "Body", "order": 4, "joint": (195, 290)},
        # Effets : traînée de l'épée (centrée sur l'arc de la main, devant le corps), halo de résurrection (centré sur le torse).
        "effects": [
            {"name": "Slash", "role": "SlashEffect", "order": 7, "joint": (290, 165), "kind": "slash", "radius": 265},
            {"name": "Halo", "role": "HaloEffect", "order": -1, "joint": (180, 200), "kind": "halo", "radius": 210},
        ],
        "anim": {"attackStyle": "Swing"},
    },
    "Archer": {
        "image": "Assets/Sprites/Units/Archer.png",
        "parts": [
            # Arc, flèche et main qui tient l'arc.
            {"name": "Weapon", "role": "Weapon", "order": 6, "joint": (290, 180),
             "poly": [(215, 40), (373, 40), (373, 285), (215, 285), (215, 170), (172, 170), (172, 143), (215, 143)],
             "holes": []},
            {"name": "FrontLeg", "role": "FrontLeg", "order": 3, "joint": (205, 282),
             "poly": [(165, 276), (250, 276), (285, 340), (285, 388), (178, 388), (178, 330)],
             "holes": []},
            {"name": "BackLeg", "role": "BackLeg", "order": 1, "joint": (122, 292),
             "poly": [(40, 300), (130, 286), (162, 300), (142, 340), (112, 388), (18, 388), (18, 352)],
             "holes": []},
            {"name": "Cape", "role": "Cape", "order": 0, "joint": (100, 205),
             "poly": [(0, 200), (100, 190), (116, 240), (92, 290), (60, 318), (0, 318)],
             "holes": []},
        ],
        "body": {"name": "Body", "role": "Body", "order": 4, "joint": (170, 280)},
        "effects": [{"name": "Halo", "role": "HaloEffect", "order": -1, "joint": (180, 200), "kind": "halo", "radius": 200}],
        "anim": {"attackStyle": "Bow"},
    },
    "Clown": {
        "image": "Assets/Sprites/Units/Clown.png",
        "parts": [
            # Bras droit et sa bombe, articulés à l'épaule.
            {"name": "Weapon", "role": "Weapon", "order": 6, "joint": (305, 292),
             "poly": [(318, 195), (445, 195), (445, 362), (305, 362), (305, 305), (318, 282)],
             "holes": [[(298, 262), (360, 262), (360, 345), (298, 345)]]},
            {"name": "FrontLeg", "role": "FrontLeg", "order": 3, "joint": (238, 336),
             "poly": [(165, 322), (258, 330), (250, 400), (242, 442), (108, 442), (108, 396), (160, 382)],
             "holes": []},
            {"name": "BackLeg", "role": "BackLeg", "order": 1, "joint": (292, 336),
             "poly": [(258, 330), (342, 330), (348, 400), (382, 442), (248, 442), (250, 400)],
             "holes": []},
            # Pointe du chapeau et son pompon : flottent comme une cape.
            {"name": "Cape", "role": "Cape", "order": 7, "joint": (262, 128),
             "poly": [(118, 58), (292, 58), (292, 100), (244, 138), (204, 150), (118, 142)],
             "holes": []},
        ],
        "body": {"name": "Body", "role": "Body", "order": 4, "joint": (270, 330)},
        "effects": [{"name": "Halo", "role": "HaloEffect", "order": -1, "joint": (270, 260), "kind": "halo", "radius": 230}],
        "anim": {"attackStyle": "Throw", "throwWindup": 40, "throwSwing": -60},
    },
    "MédecinDePeste": {
        "image": "Assets/Sprites/Units/Médecin de peste.png",
        "scale": 0.5,
        "parts": [
            # Seringue et main droite.
            {"name": "Weapon", "role": "Weapon", "order": 6, "joint": (880, 740),
             # Le bord droit du chapeau reste sur le corps (haut gauche exclu).
             "poly": [(1010, 330), (1125, 330), (1125, 640), (995, 822), (900, 845), (818, 762), (840, 640),
                      (915, 560), (985, 470), (1010, 470)],
             "holes": []},
            {"name": "FrontLeg", "role": "FrontLeg", "order": 3, "joint": (725, 1050),
             "poly": [(618, 1040), (905, 1040), (905, 1225), (618, 1225)],
             "holes": []},
            {"name": "BackLeg", "role": "BackLeg", "order": 1, "joint": (400, 1050),
             "poly": [(255, 1040), (505, 1040), (505, 1225), (255, 1225)],
             "holes": []},
        ],
        "body": {"name": "Body", "role": "Body", "order": 4, "joint": (560, 1000)},
        "effects": [
            {"name": "Glow", "role": "SlashEffect", "order": 7, "joint": (1095, 370), "kind": "glow", "radius": 110,
             "color": (140, 255, 120)},
            {"name": "Halo", "role": "HaloEffect", "order": -1, "joint": (600, 650), "kind": "halo", "radius": 620},
        ],
        "anim": {"attackStyle": "Thrust", "thrustReach": 0.045},
    },
    "Ogre": {
        "image": "Assets/Sprites/Units/Ogre.png",
        "parts": [
            # Masse, manche et poing avant, articulés au poing avant. La main gauche reste sur le corps :
            # le manche passe dessous, d'où trois polygones (tête et haut du manche, milieu, poing et pommeau).
            {"name": "Weapon", "role": "Weapon", "order": 6, "joint": (305, 300),
             "polys": [
                 [(0, 0), (171, 0), (171, 82), (158, 90), (138, 100), (138, 122), (168, 154), (180, 166),
                  (172, 176), (150, 163), (126, 143), (110, 143),
                  (100, 172), (0, 172)],
                 [(222, 218), (282, 262), (286, 272), (262, 290), (214, 240)],
                 [(276, 262), (326, 262), (332, 300), (340, 316), (388, 318), (388, 382), (330, 382), (326, 342),
                  (300, 338), (274, 330), (268, 290)],
             ],
             "holes": [[(118, 118), (182, 150), (174, 176), (108, 150)],
                       [(222, 214), (286, 262), (290, 274), (262, 294), (210, 242)]]},
            {"name": "FrontLeg", "role": "FrontLeg", "order": 3, "joint": (304, 352),
             "poly": [(280, 344), (338, 344), (350, 452), (258, 452), (268, 396)],
             "holes": []},
            {"name": "BackLeg", "role": "BackLeg", "order": 1, "joint": (166, 350),
             "poly": [(124, 344), (200, 344), (204, 452), (92, 452), (104, 400)],
             "holes": []},
        ],
        "body": {"name": "Body", "role": "Body", "order": 4, "joint": (232, 330)},
        "effects": [
            {"name": "Halo", "role": "HaloEffect", "order": -1, "joint": (230, 230), "kind": "halo", "radius": 250},
        ],
        # Coup de masse : levée en arrière (et tenue pendant la charge devant un rempart), puis abattue devant.
        "anim": {"attackStyle": "Throw", "throwWindup": 22, "throwSwing": -115},
    },
    "Ninja": {
        "image": "Assets/Sprites/Units/Ninja.png",
        "parts": [
            # Avant-bras droit et poing qui lancent le shuriken (ou frappent au poignard).
            {"name": "Weapon", "role": "Weapon", "order": 6, "joint": (342, 272),
             "poly": [(358, 258), (471, 258), (471, 462), (358, 462), (338, 330)],
             "holes": [[(330, 250), (430, 250), (430, 380), (330, 380)]]},
            {"name": "FrontLeg", "role": "FrontLeg", "order": 3, "joint": (322, 350),
             "poly": [(280, 340), (442, 340), (452, 530), (330, 530), (300, 450)],
             "holes": []},
            {"name": "BackLeg", "role": "BackLeg", "order": 1, "joint": (200, 345),
             "poly": [(20, 338), (242, 338), (222, 420), (162, 480), (152, 530), (0, 530), (0, 470)],
             "holes": []},
        ],
        "body": {"name": "Body", "role": "Body", "order": 4, "joint": (260, 340)},
        "effects": [{"name": "Halo", "role": "HaloEffect", "order": -1, "joint": (240, 260), "kind": "halo", "radius": 260}],
        "anim": {"attackStyle": "Throw", "throwWindup": 50, "throwSwing": -30},
    },
    "Prêtre": {
        "image": "Assets/Sprites/Units/Prêtre.png",
        "parts": [
            # Bâton à croix et main qui le tient.
            {"name": "Weapon", "role": "Weapon", "order": 6, "joint": (200, 195),
             "poly": [(185, 0), (284, 0), (284, 347), (185, 347)],
             "holes": []},
            {"name": "FrontLeg", "role": "FrontLeg", "order": 3, "joint": (150, 297),
             "poly": [(120, 295), (182, 295), (182, 347), (120, 347)],
             "holes": []},
            {"name": "BackLeg", "role": "BackLeg", "order": 1, "joint": (85, 300),
             "poly": [(50, 300), (118, 300), (118, 347), (50, 347)],
             "holes": []},
        ],
        "body": {"name": "Body", "role": "Body", "order": 4, "joint": (140, 290)},
        "effects": [
            {"name": "Glow", "role": "SlashEffect", "order": 7, "joint": (205, 72), "kind": "glow", "radius": 80,
             "color": (255, 226, 120)},
            {"name": "Halo", "role": "HaloEffect", "order": -1, "joint": (140, 180), "kind": "halo", "radius": 190},
        ],
        "anim": {"attackStyle": "Cast"},
    },
}


def scaled(cfg):
    """Configuration ramenée à l'échelle de l'image réduite (grandes images : planche plus légère)."""
    k = cfg.get("scale", 1.0)
    if k == 1.0:
        return cfg

    def pt(p):
        return (p[0] * k, p[1] * k)

    out = dict(cfg)
    out["parts"] = [dict(p, joint=pt(p["joint"]), polys=[[pt(q) for q in poly] for poly in polygons(p)],
                         holes=[[pt(q) for q in h] for h in p["holes"]]) for p in cfg["parts"]]
    out["body"] = dict(cfg["body"], joint=pt(cfg["body"]["joint"]))
    out["effects"] = [dict(e, joint=pt(e["joint"]), radius=int(e["radius"] * k)) for e in cfg.get("effects", [])]
    return out


def polygons(part):
    """Polygones d'un morceau : "poly" (un seul) ou "polys" (plusieurs, réunis)."""
    return part["polys"] if "polys" in part else [part["poly"]]


def polygon_mask(size, *polys):
    mask = Image.new("L", size, 0)
    draw = ImageDraw.Draw(mask)
    for poly in polys:
        draw.polygon(poly, fill=255)
    return mask


def cut(unit):
    cfg = scaled(UNITS[unit])
    im = Image.open(os.path.join(ROOT, cfg["image"])).convert("RGBA")
    k = cfg.get("scale", 1.0)
    if k != 1.0:
        im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
    w, h = im.size
    taken = Image.new("L", (w, h), 0)
    layers = []
    for part in cfg["parts"]:
        mask = polygon_mask((w, h), *polygons(part))
        # Seulement les pixels pas encore pris par un morceau précédent.
        free = Image.eval(taken, lambda v: 255 - v)
        mask = Image.composite(mask, Image.new("L", (w, h), 0), free)
        layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        layer.paste(im, (0, 0), mask)
        layers.append((part, layer))
        taken = Image.composite(Image.new("L", (w, h), 255), taken, mask)

    body = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    body.paste(im, (0, 0), Image.eval(taken, lambda v: 255 - v))
    # Trous bouchés : pixels pris par un morceau, opaques dans l'image d'origine, dans une zone à boucher.
    for part, layer in layers:
        for hole in part["holes"]:
            zone = polygon_mask((w, h), hole)
            alpha = layer.split()[3]
            fill = Image.composite(alpha, Image.new("L", (w, h), 0), zone)
            fill = fill.point(lambda v: 255 if v > 128 else 0)
            dark = im.point(lambda v: int(v * HOLE_DARKNESS))
            dark.putalpha(255)
            body.paste(dark, (0, 0), fill)
    layers.append((cfg["body"], body))
    return im, layers


def blocky(img):
    """Ramène un effet dessiné finement à la grille de gros pixels des unités."""
    small = img.resize((max(1, img.width // BLOCK), max(1, img.height // BLOCK)), Image.NEAREST)
    return small.resize((small.width * BLOCK, small.height * BLOCK), Image.NEAREST)


def slash_effect(radius):
    """Croissant lumineux balayé par l'épée, de l'arrière-haut vers l'avant-bas (unité tournée à droite)."""
    import math
    size = radius * 2 + BLOCK * 4
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    c = size / 2
    start, end = math.radians(115), math.radians(-25)      # arc de la pointe, devant le corps
    for y in range(0, size, 2):
        for x in range(0, size, 2):
            dx, dy = x - c, c - y
            r = math.hypot(dx, dy)
            a = math.atan2(dy, dx)
            if not (end <= a <= start):
                continue
            t = (start - a) / (start - end)                 # 0 au départ, 1 à l'arrivée
            thick = 0.30 * math.sin(math.pi * min(1.0, t * 1.15)) + 0.02
            inner = radius * (1 - thick)
            if inner <= r <= radius:
                k = (r - inner) / max(1.0, radius - inner)  # 0 dedans, 1 au bord extérieur
                if k > 0.75:
                    col = (250, 252, 255, 255)
                elif k > 0.4:
                    col = (150, 210, 255, 235)
                else:
                    col = (60, 120, 230, int(200 * t + 40))
                for oy in range(2):
                    for ox in range(2):
                        img.putpixel((min(size - 1, x + ox), min(size - 1, y + oy)), col)
    return blocky(img)


def halo_effect(radius):
    """Halo doré de résurrection, avec quelques étincelles en croix."""
    import math
    import random
    rnd = random.Random(5)
    size = radius * 2
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    c = size / 2
    for y in range(size):
        for x in range(size):
            d = math.hypot(x - c, y - c) / radius
            if d < 1:
                a = int(150 * (1 - d) ** 1.4)
                img.putpixel((x, y), (255, 214, 90, a))
    img = blocky(img)
    for _ in range(9):                                   # étincelles
        a = rnd.uniform(0, 2 * math.pi)
        d = rnd.uniform(0.45, 0.9) * radius
        x = int((c + math.cos(a) * d) // BLOCK * BLOCK)
        y = int((c + math.sin(a) * d) // BLOCK * BLOCK)
        for ox, oy in ((0, 0), (BLOCK, 0), (-BLOCK, 0), (0, BLOCK), (0, -BLOCK)):
            for yy in range(BLOCK):
                for xx in range(BLOCK):
                    px, py = x + ox + xx, y + oy + yy
                    if 0 <= px < size and 0 <= py < size:
                        img.putpixel((px, py), (255, 246, 180, 255))
    return img


def glow_effect(radius, color):
    """Lueur colorée (soin, bonus) avec quelques étincelles en croix."""
    import math
    import random
    rnd = random.Random(7)
    size = radius * 2
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    c = size / 2
    for y in range(size):
        for x in range(size):
            d = math.hypot(x - c, y - c) / radius
            if d < 1:
                img.putpixel((x, y), color + (int(200 * (1 - d) ** 1.6),))
    block = max(2, radius // 10)
    small = img.resize((max(1, size // block), max(1, size // block)), Image.NEAREST)
    img = small.resize((small.width * block, small.height * block), Image.NEAREST)
    light = tuple(min(255, v + 80) for v in color) + (255,)
    for _ in range(6):
        a = rnd.uniform(0, 2 * math.pi)
        d = rnd.uniform(0.3, 0.75) * radius
        x, y = int(c + math.cos(a) * d), int(c + math.sin(a) * d)
        for ox, oy in ((0, 0), (block, 0), (-block, 0), (0, block), (0, -block)):
            for yy in range(block):
                for xx in range(block):
                    px, py = x + ox + xx, y + oy + yy
                    if 0 <= px < img.width and 0 <= py < img.height:
                        img.putpixel((px, py), light)
    return img


def main():
    unit = sys.argv[1] if len(sys.argv) > 1 else "Paladin"
    preview = sys.argv[sys.argv.index("--preview") + 1] if "--preview" in sys.argv else None
    cfg = scaled(UNITS[unit])
    im, layers = cut(unit)
    w, h = im.size
    pivot_x, pivot_y = w / 2, h / 2          # pivot de l'image d'origine (centre)

    # Planche : morceaux recadrés côte à côte, 4 px de marge.
    pad = 4
    crops = []
    for part, layer in layers:
        box = layer.getbbox() or (0, 0, 1, 1)
        crops.append((part, layer.crop(box), box))
    for effect in cfg.get("effects", []):
        if effect["kind"] == "slash":
            img = slash_effect(effect["radius"])
        elif effect["kind"] == "glow":
            img = glow_effect(effect["radius"], effect["color"])
        else:
            img = halo_effect(effect["radius"])
        jx, jy = effect["joint"]
        # Boîte fictive centrée sur l'articulation : le pivot tombe au centre de l'effet.
        box = (jx - img.width / 2, jy - img.height / 2, jx + img.width / 2, jy + img.height / 2)
        crops.append((effect, img, box))
    # Rangement en étagères (planche de 2048 px de large au plus).
    max_w = max(2048, max(c[1].width for c in crops) + 2 * pad)
    places = []
    x = y = pad
    row_h = 0
    for part, crop, box in crops:
        if x + crop.width + pad > max_w:
            x = pad
            y += row_h + pad
            row_h = 0
        places.append((x, y))
        x += crop.width + pad
        row_h = max(row_h, crop.height)
    sheet_w = max(px + c[1].width for (px, _), c in zip(places, crops)) + pad
    sheet_h = y + row_h + pad
    sheet = Image.new("RGBA", (sheet_w, sheet_h), (0, 0, 0, 0))
    meta = {"unit": unit, "sourceWidth": w, "sourceHeight": h, "sourceScale": cfg.get("scale", 1.0),
            "anim": cfg.get("anim", {}), "parts": []}
    for (part, crop, box), (x, y) in zip(crops, places):
        sheet.paste(crop, (x, y))
        jx, jy = part["joint"]
        meta["parts"].append({
            "name": f"{unit}_{part['name']}",
            "role": part["role"],
            "order": part["order"],
            # rectangle dans la planche, origine en bas à gauche (convention Unity)
            "x": x, "y": sheet_h - y - crop.height, "w": crop.width, "h": crop.height,
            # pivot = articulation, relatif au rectangle (0..1, depuis le bas à gauche)
            "pivotX": (jx - box[0]) / crop.width,
            "pivotY": (box[3] - jy) / crop.height,
            # articulation par rapport au pivot de l'image d'origine, en pixels (y vers le haut)
            "jointX": jx - pivot_x,
            "jointY": pivot_y - jy,
        })

    if preview:
        os.makedirs(preview, exist_ok=True)
        colors = [(255, 80, 80), (80, 200, 255), (120, 255, 120), (255, 220, 60), (220, 120, 255), (255, 255, 255)]
        over = Image.new("RGBA", (w, h), (70, 70, 70, 255))
        for i, (part, layer) in enumerate(layers):
            tint = Image.new("RGBA", (w, h), colors[i % len(colors)] + (255,))
            mixed = Image.blend(layer, tint, 0.45)
            mixed.putalpha(layer.split()[3])
            over.alpha_composite(mixed)
        over.resize((w * 2, h * 2), Image.NEAREST).save(os.path.join(preview, f"{unit}_parts.png"))
        sheet.save(os.path.join(preview, f"{unit}Rig.png"))
        print("aperçu écrit")
        return

    os.makedirs(OUT_DIR, exist_ok=True)
    sheet.save(os.path.join(OUT_DIR, f"{unit}Rig.png"))
    with open(os.path.join(OUT_DIR, f"{unit}Rig.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=1)
    print(f"{len(layers)} morceaux, planche {sheet_w}x{sheet_h}")


if __name__ == "__main__":
    main()
