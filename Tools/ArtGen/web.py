"""Images du site web (deploy/VM1/nginx/html/site/), faites avec les sprites du jeu.

Usage, depuis la racine du dépôt : python Tools/ArtGen/web.py
"""
from pathlib import Path

from PIL import Image, ImageDraw

SPRITES = Path("Assets/Sprites")
OUT = Path("deploy/VM1/nginx/html/site")
CELL = 64
UNITS = {
    "archer": "Archer", "paladin": "Paladin", "clown": "Clown", "ninja": "Ninja",
    "medecin": "Médecin de peste", "plombier": "Plombier_ia", "pretre": "Prêtre",
}
TRAINING = ["Chapiteau", "Laboratoire", "Atelier", "Dojo", "Chapelle"]


def trimmed(path):
    image = Image.open(SPRITES / path).convert("RGBA")
    return image.crop(image.getbbox())


def unit(name, height):
    image = trimmed(f"Units/{UNITS[name]}.png")
    return image.resize((round(image.width * height / image.height), height), Image.LANCZOS)


def scene():
    """Attaque d'un village : à gauche de l'herbe (sous le panneau de titre), puis les troupes, puis le village."""
    grass = Image.open(SPRITES / "Terrain/Grass.png").convert("RGBA")
    image = Image.new("RGBA", (30 * CELL, 11 * CELL))
    for x in range(0, image.width, grass.width):
        for y in range(0, image.height, grass.height):
            image.paste(grass, (x, y))

    def building(name, x, y):
        image.alpha_composite(Image.open(SPRITES / f"Buildings/{name}.png").convert("RGBA"), (x * CELL, y * CELL))

    # Ligne de remparts ouverte au milieu : c'est par là que passent les troupes
    for y in (0, 1, 2, 3, 7, 8, 9, 10):
        building("Rempart", 20, y)
    for name, x, y in [("Banque", 22, 0), ("Chapelle", 26, 1), ("Canon", 21, 2), ("Canon", 21, 8), ("Maison", 24, 4),
                       ("Mortier", 28, 2), ("Ferme", 28, 5), ("Atelier", 22, 9), ("Baliste", 25, 9), ("Dojo", 27, 8)]:
        building(name, x, y)

    # Triées de haut en bas : une troupe plus basse passe devant
    for name, x, y, height in [("archer", 17.9, 1.7, 92), ("paladin", 19.2, 3.9, 100), ("ninja", 21.2, 4.5, 88),
                               ("clown", 17.8, 4.6, 96), ("medecin", 18.9, 6.2, 100), ("pretre", 17.8, 7.9, 96)]:
        sprite = unit(name, height)
        left, top = round(x * CELL), round(y * CELL)
        shadow = Image.new("RGBA", image.size)
        foot = top + height
        ImageDraw.Draw(shadow).ellipse((left + 8, foot - 10, left + sprite.width - 8, foot + 6), fill=(20, 40, 20, 90))
        image.alpha_composite(shadow)
        image.alpha_composite(sprite, (left, top))
    return image


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    scene().convert("RGB").save(OUT / "scene.webp", quality=82, method=6)
    for name in UNITS:
        unit(name, 192).save(OUT / f"{name}.webp", quality=88, method=6)
    for name in TRAINING:
        trimmed(f"Buildings/{name}.png").save(OUT / f"{name.lower()}.webp", lossless=True, method=6)
    Image.open(SPRITES / "Buildings/Maison.png").resize((64, 64), Image.LANCZOS).save(OUT / "icone.png", optimize=True)


if __name__ == "__main__":
    main()
