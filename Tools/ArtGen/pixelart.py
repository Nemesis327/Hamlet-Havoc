# -*- coding: utf-8 -*-
"""Briques de dessin pixel art partagées par les générateurs (bâtiments...)."""
import math

from PIL import Image

OUTLINE = (22, 18, 30, 255)


def rgba(c, a=255):
    return (c[0], c[1], c[2], a) if len(c) == 3 else c


def band(x, y, tone, top):
    """Ton entier d'après une valeur continue ; tramage seulement près de la frontière."""
    t = math.floor(tone)
    frac = tone - t
    if 0.4 < frac < 0.6 and (x + y) % 2 == 0:
        t += 1
    elif frac >= 0.6:
        t += 1
    return int(max(0, min(top, t)))


class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.px = [[None] * w for _ in range(h)]

    def set(self, x, y, c):
        x, y = int(round(x)), int(round(y))
        if 0 <= x < self.w and 0 <= y < self.h:
            self.px[y][x] = rgba(c)

    def get(self, x, y):
        if 0 <= x < self.w and 0 <= y < self.h:
            return self.px[y][x]
        return None

    def fill(self, x0, y0, x1, y1, c):
        for y in range(int(y0), int(y1) + 1):
            for x in range(int(x0), int(x1) + 1):
                self.set(x, y, c)

    def hline(self, x0, x1, y, c):
        self.fill(x0, y, x1, y, c)

    def vline(self, x, y0, y1, c):
        self.fill(x, y0, x, y1, c)

    def ellipse(self, cx, cy, rx, ry, c, shade=None):
        """Ellipse pleine ; shade(nx, ny) -> couleur pour un ombrage."""
        for y in range(int(cy - ry) - 1, int(cy + ry) + 2):
            for x in range(int(cx - rx) - 1, int(cx + rx) + 2):
                nx, ny = (x - cx) / max(0.5, rx), (y - cy) / max(0.5, ry)
                if nx * nx + ny * ny <= 1.0:
                    self.set(x, y, shade(nx, ny) if shade else c)

    def polygon(self, points, c):
        """Polygone plein (règle pair-impair), couleur fixe ou fonction (x, y) -> couleur."""
        ys = [p[1] for p in points]
        for y in range(int(min(ys)), int(max(ys)) + 1):
            yc = y + 0.5
            xs = []
            n = len(points)
            for i in range(n):
                (x0, y0), (x1, y1) = points[i], points[(i + 1) % n]
                if (y0 <= yc < y1) or (y1 <= yc < y0):
                    xs.append(x0 + (yc - y0) * (x1 - x0) / (y1 - y0))
            xs.sort()
            for a, b in zip(xs[::2], xs[1::2]):
                for x in range(int(math.ceil(a - 0.5)), int(math.floor(b - 0.5)) + 1):
                    self.set(x, y, c(x, y) if callable(c) else c)

    def outline(self, color=OUTLINE):
        """Contour d'un pixel autour de tout ce qui est opaque (4-voisins)."""
        add = []
        for y in range(self.h):
            for x in range(self.w):
                if self.px[y][x] is not None:
                    continue
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    c = self.get(x + dx, y + dy)
                    if c is not None and c[3] == 255 and c != rgba(color):
                        add.append((x, y))
                        break
        for x, y in add:
            self.px[y][x] = rgba(color)

    def image(self, scale):
        im = Image.new("RGBA", (self.w, self.h), (0, 0, 0, 0))
        for y in range(self.h):
            for x in range(self.w):
                if self.px[y][x] is not None:
                    im.putpixel((x, y), self.px[y][x])
        return im.resize((self.w * scale, self.h * scale), Image.NEAREST)
