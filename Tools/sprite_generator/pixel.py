"""Petite boîte à outils de dessin pixel art (PIL) utilisée par generate.py."""
import math
import random
from PIL import Image, ImageDraw

OUTLINE = (34, 24, 30, 255)


def rgba(c, a=None):
    if c is None:
        return None
    if len(c) == 3:
        return (c[0], c[1], c[2], 255 if a is None else a)
    return c if a is None else (c[0], c[1], c[2], a)


def mix(a, b, t):
    a, b = rgba(a), rgba(b)
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(4))


class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        self.px = self.im.load()

    # --- pixels -----------------------------------------------------------
    def get(self, x, y):
        if 0 <= x < self.w and 0 <= y < self.h:
            return self.px[x, y]
        return (0, 0, 0, 0)

    def put(self, x, y, c):
        """Pose un pixel en mélangeant l'alpha (les couleurs semi-transparentes se superposent)."""
        x, y = int(round(x)), int(round(y))
        if c is None or not (0 <= x < self.w and 0 <= y < self.h):
            return
        c = rgba(c)
        if c[3] >= 255:
            self.px[x, y] = c
            return
        if c[3] <= 0:
            return
        d = self.px[x, y]
        a = c[3] / 255.0
        da = d[3] / 255.0
        oa = a + da * (1 - a)
        if oa <= 0:
            return
        col = tuple(int(round((c[i] * a + d[i] * da * (1 - a)) / oa)) for i in range(3))
        self.px[x, y] = col + (int(round(oa * 255)),)

    def erase(self, x, y):
        if 0 <= x < self.w and 0 <= y < self.h:
            self.px[x, y] = (0, 0, 0, 0)

    # --- formes -----------------------------------------------------------
    def rect(self, x0, y0, x1, y1, c):
        for y in range(int(y0), int(y1) + 1):
            for x in range(int(x0), int(x1) + 1):
                self.put(x, y, c)

    def hline(self, x0, x1, y, c):
        self.rect(min(x0, x1), y, max(x0, x1), y, c)

    def vline(self, x, y0, y1, c):
        self.rect(x, min(y0, y1), x, max(y0, y1), c)

    def line(self, x0, y0, x1, y1, c):
        x0, y0, x1, y1 = int(round(x0)), int(round(y0)), int(round(x1)), int(round(y1))
        dx, dy = abs(x1 - x0), -abs(y1 - y0)
        sx, sy = (1 if x0 < x1 else -1), (1 if y0 < y1 else -1)
        err = dx + dy
        while True:
            self.put(x0, y0, c)
            if x0 == x1 and y0 == y1:
                break
            e2 = 2 * err
            if e2 >= dy:
                err += dy
                x0 += sx
            if e2 <= dx:
                err += dx
                y0 += sy

    def polyline(self, pts, c):
        for (a, b) in zip(pts, pts[1:]):
            self.line(a[0], a[1], b[0], b[1], c)

    def ellipse(self, cx, cy, rx, ry, c):
        for y in range(int(cy - ry - 1), int(cy + ry + 2)):
            for x in range(int(cx - rx - 1), int(cx + rx + 2)):
                if rx <= 0 or ry <= 0:
                    continue
                if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1.0:
                    self.put(x, y, c)

    def circle(self, cx, cy, r, c):
        self.ellipse(cx, cy, r, r, c)

    def polygon(self, pts, c):
        layer = Image.new("RGBA", (self.w, self.h), (0, 0, 0, 0))
        ImageDraw.Draw(layer).polygon([(int(round(x)), int(round(y))) for x, y in pts], fill=rgba(c))
        lp = layer.load()
        for y in range(self.h):
            for x in range(self.w):
                if lp[x, y][3]:
                    self.put(x, y, lp[x, y])

    def blob(self, cx, cy, r, c, seed, jag=0.35, erase=False):
        """Forme irrégulière (trou, éclaboussure, fumée)."""
        rng = random.Random(seed)
        n = 10
        radii = [r * (1 - jag + rng.random() * jag * 2) for _ in range(n)]
        for y in range(int(cy - r * 1.6), int(cy + r * 1.6) + 1):
            for x in range(int(cx - r * 1.6), int(cx + r * 1.6) + 1):
                ang = math.atan2(y - cy, x - cx) % (2 * math.pi)
                i = ang / (2 * math.pi) * n
                i0 = int(i) % n
                t = i - int(i)
                rr = radii[i0] * (1 - t) + radii[(i0 + 1) % n] * t
                if math.hypot(x - cx, y - cy) <= rr:
                    if erase:
                        self.erase(x, y)
                    else:
                        self.put(x, y, c)

    def crack(self, x, y, length, c, seed, dx=0.0, dy=1.0):
        """Fissure en zigzag."""
        rng = random.Random(seed)
        pts = [(x, y)]
        for _ in range(length):
            x += dx + rng.choice((-1, 0, 0, 1))
            y += dy + (rng.choice((-1, 0, 1)) if dx else 0)
            pts.append((x, y))
            if rng.random() < 0.18:
                bx, by = x, y
                for _ in range(rng.randint(1, 3)):
                    bx += rng.choice((-1, 1))
                    by += rng.choice((0, 1))
                    self.put(bx, by, c)
        self.polyline(pts, c)

    # --- finitions ----------------------------------------------------------
    def outline(self, c=OUTLINE, threshold=180):
        """Ajoute un contour d'1 pixel autour des pixels opaques."""
        src = self.im.copy().load()
        for y in range(self.h):
            for x in range(self.w):
                if src[x, y][3] > 20:
                    continue
                for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                    if 0 <= nx < self.w and 0 <= ny < self.h and src[nx, ny][3] >= threshold:
                        self.px[x, y] = rgba(c)
                        break

    def paste(self, other, ox, oy):
        for y in range(other.h):
            for x in range(other.w):
                p = other.px[x, y]
                if p[3]:
                    self.put(x + ox, y + oy, p)

    def tint(self, color, amount):
        for y in range(self.h):
            for x in range(self.w):
                p = self.px[x, y]
                if p[3]:
                    m = mix(p, rgba(color, p[3]), amount)
                    self.px[x, y] = m[:3] + (p[3],)

    def fade(self, alpha_mult):
        for y in range(self.h):
            for x in range(self.w):
                p = self.px[x, y]
                if p[3]:
                    self.px[x, y] = p[:3] + (int(p[3] * alpha_mult),)


class Sheet:
    """Planche de sprites : une ligne par animation, cellules de taille fixe + métadonnées JSON."""

    def __init__(self, name, cell_w, cell_h, pivot):
        self.name = name
        self.cw, self.ch = cell_w, cell_h
        self.pivot = pivot
        self.rows = []  # (anim_name, [Canvas])

    def add(self, anim, frames):
        self.rows.append((anim, frames))

    def save(self, folder):
        import json
        import os
        cols = max(len(f) for _, f in self.rows)
        im = Image.new("RGBA", (cols * self.cw, len(self.rows) * self.ch), (0, 0, 0, 0))
        cells = []
        for r, (anim, frames) in enumerate(self.rows):
            for i, fr in enumerate(frames):
                im.paste(fr.im, (i * self.cw, r * self.ch))
                cells.append({"name": f"{self.name}_{anim}_{i}", "anim": anim, "index": i,
                              "x": i * self.cw, "y": r * self.ch})
        os.makedirs(folder, exist_ok=True)
        im.save(os.path.join(folder, self.name + ".png"))
        meta = {"name": self.name, "cellWidth": self.cw, "cellHeight": self.ch, "pivotX": self.pivot[0],
                "pivotY": self.pivot[1], "pixelsPerUnit": 16, "textureHeight": im.height, "cells": cells}
        with open(os.path.join(folder, self.name + ".json"), "w", encoding="utf-8") as f:
            json.dump(meta, f, indent=1)
        return im
