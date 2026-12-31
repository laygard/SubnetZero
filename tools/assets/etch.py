"""Fine details of a weapon that need no triangles: engraved and painted letters, seams, pins, stamped hollows, knurling and scratches.

They are drawn as flat pictures of the left, the right, the upper and the rear side. surface() in modeling.py lays them over the finished shape while baking,
so they end up in the color, the relief and the shine of the baked pictures. Units are meters, places are those of the builders: y to the muzzle, z up.
Red is the depth below the surface (128 is level), green is light paint, blue is bare metal, alpha is dirt.
"""
import math

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SCALE = 12000  # dots per meter
FONT = "Inter-Bold.otf"  # SIL Open Font License, apt: fonts-inter
DEEPEST = 0.0006  # a full step of red, from 128 to 0


class Side:
    """One view of the weapon. low and high are the borders of the picture: z for the sides, x for the top.
    Only what lies between near and far on the third axis is drawn on: x for the sides, counted from the middle, z for the top, y towards the shooter for the back."""

    def __init__(self, view, y0, y1, low, high, near=0.0, far=1.0):
        self.near, self.far = near, far
        self.view, self.y0, self.y1, self.low, self.high = view, y0, y1, low, high
        size = (round((y1 - y0) * SCALE), round((high - low) * SCALE))
        self.depth, self.paint, self.bare = (Image.new("L", size, value) for value in (128, 0, 0))
        self.tint = None  # colors that lie on top, only where something was drawn with chalk or color

    def dot(self, y, v):
        """Place in the picture. On the left side the muzzle is on the left hand of whoever looks at it."""
        along = (self.y1 - y) if self.view == "left" else (y - self.y0)
        # Seen from above with the muzzle on the right, the right side of the weapon is below.
        return along * SCALE, (v - self.low if self.view == "top" else self.high - v) * SCALE

    def _draw(self, layer, shape):
        shape(ImageDraw.Draw(getattr(self, layer)))

    def _level(self, depth):
        return round(max(0, min(255, 128 - depth / DEEPEST * 128)))

    def text(self, words, y, v, size, depth=0.0002, paint=0.0, turn=0, anchor="mm", font=FONT):
        """size is the height of a capital letter. turn in degrees against the clock, as somebody sees it who looks at this side."""
        font = ImageFont.truetype(font, max(6, round(size * SCALE / 0.73)))
        left, top, right, bottom = font.getbbox(words, anchor=anchor)
        half = math.ceil(max(abs(left), abs(top), abs(right), abs(bottom))) + 4
        stamp = Image.new("L", (half * 2, half * 2), 0)
        ImageDraw.Draw(stamp).text((half, half), words, fill=255, font=font, anchor=anchor)
        stamp = stamp.rotate(turn, Image.BICUBIC)
        px, py = self.dot(y, v)
        corner = (round(px - half), round(py - half))
        if depth:
            self.depth.paste(self._level(depth), corner, stamp)
        if paint:
            self.paint.paste(round(255 * paint), corner, stamp)

    def line(self, points, width, depth=0.00035, paint=0.0):
        points = [self.dot(*p) for p in points]
        for layer, value in (("depth", self._level(depth) if depth else None), ("paint", round(255 * paint) if paint else None)):
            if value is not None:
                self._draw(layer, lambda pen: pen.line(points, fill=value, width=max(1, round(width * SCALE)), joint="curve"))

    def ring(self, y, v, radius, width, depth=0.0003):
        px, py = self.dot(y, v)
        r = radius * SCALE
        self._draw("depth", lambda pen: pen.ellipse((px - r, py - r, px + r, py + r), outline=self._level(depth), width=max(1, round(width * SCALE))))

    def disc(self, y, v, radius, depth=0.0003, paint=0.0):
        px, py = self.dot(y, v)
        r = radius * SCALE
        if depth:
            self._draw("depth", lambda pen: pen.ellipse((px - r, py - r, px + r, py + r), fill=self._level(depth)))
        if paint:
            self._draw("paint", lambda pen: pen.ellipse((px - r, py - r, px + r, py + r), fill=round(255 * paint)))

    def pin(self, y, v, radius):
        """End of a pushed-in pin: gap around it, turned dent in the middle."""
        self.ring(y, v, radius + 0.00018, 0.00022, 0.0005)
        self.ring(y, v, radius * 0.62, 0.0002, 0.00016)
        self.disc(y, v, radius * 0.22, 0.0003)

    def panel(self, y0, y1, v0, v1, radius, depth=0.0003, soft=0.0004):
        """Pressed or milled area with round corners. A negative depth stands out."""
        (ax, ay), (bx, by) = self.dot(y0, v0), self.dot(y1, v1)
        mask = Image.new("L", self.depth.size, 0)
        area = (min(ax, bx), min(ay, by), max(ax, bx), max(ay, by))
        ImageDraw.Draw(mask).rounded_rectangle(area, radius * SCALE, fill=255)
        edge = soft * SCALE * 2
        cut = tuple(round(v) for v in (max(0, area[0] - edge), max(0, area[1] - edge), min(mask.width, area[2] + edge), min(mask.height, area[3] + edge)))
        part = mask.crop(cut).filter(ImageFilter.GaussianBlur(soft * SCALE / 2))
        self.depth.paste(self._level(depth), cut[:2], part)
        # The outer edge is bright from use, dirt stays right behind it.
        pen, wide = ImageDraw.Draw(self.bare), max(2, round(0.00022 * SCALE))
        pen.rounded_rectangle(tuple(v + d for v, d in zip(area, (-wide, -wide, wide, wide))), radius * SCALE + wide, outline=120, width=wide)
        ImageDraw.Draw(self.depth).rounded_rectangle(tuple(v + d for v, d in zip(area, (wide, wide, -wide, -wide))), radius * SCALE, outline=self._level(max(depth, 0) + 0.0003), width=wide)

    def diamonds(self, points, pitch=0.0011, depth=0.0004, slant=0.62):
        """Checkering: two sets of cuts across each other leave small pyramids."""
        mask = Image.new("L", self.depth.size, 0)
        corners = [self.dot(*p) for p in points]
        ImageDraw.Draw(mask).polygon(corners, fill=255)
        x0, y0 = (int(min(c[i] for c in corners)) for i in (0, 1))
        x1, y1 = (int(max(c[i] for c in corners)) + 1 for i in (0, 1))
        gy, gx = np.mgrid[y0:y1, x0:x1] / SCALE / pitch
        cuts = [np.abs(((gx * slant + gy * sign) % 1) * 2 - 1) for sign in (1, -1)]
        tile = 128 - (1 - np.minimum(*cuts) ** 0.8) * depth / DEEPEST * 128
        self.depth.paste(Image.fromarray(np.clip(tile, 0, 255).astype("u1")), (x0, y0), mask.crop((x0, y0, x1, y1)))

    def scroll(self, y, v, radius, start=0.0, turns=1.6, side=1, width=0.0004, depth=0.00025):
        """Curl of an old hand engraving with small leaves outside."""
        points = []
        for i in range(37):
            t = i / 36
            a, r = math.radians(start) + side * turns * 2 * math.pi * t, radius * (1 - 0.86 * t)
            points.append((y + r * math.cos(a), v + r * math.sin(a)))
            if i % 4 == 0 and i < 24:
                b = a - side * 0.5
                self.line([points[-1], (y + r * 1.32 * math.cos(b), v + r * 1.32 * math.sin(b))], width * 0.8, depth)
        self.line(points, width, depth)

    def worn(self, points, width, rng, strength=0.75):
        """Edge that has lost its finish: many short bare spots along a line, dense in the middle."""
        for (ya, va), (yb, vb) in zip(points, points[1:]):
            length = math.hypot(yb - ya, vb - va)
            for _ in range(round(length * 9000)):
                t, off = rng.uniform(0, 1), rng.normal(0, width / 2.6)
                # Some stretches are touched more often than others.
                often = 0.5 + 0.5 * math.sin(t * length * 170 + ya * 900) * math.sin(t * length * 61 + 2)
                if rng.uniform(0, 1) > 0.25 + 0.75 * often:
                    continue
                y, v = ya + (yb - ya) * t, va + (vb - va) * t + off
                size = rng.uniform(0.0003, 0.0022)
                a, b = self.dot(y - size * (yb - ya) / length, v - size * (vb - va) / length), self.dot(y + size * (yb - ya) / length, v + size * (vb - va) / length)
                level = int(255 * strength * rng.uniform(0.35, 1) * math.exp(-((off / width) ** 2)))
                self._draw("bare", lambda pen: pen.line([a, b], fill=level, width=int(rng.choice((1, 2, 3)))))

    def grind(self, y0, y1, v0, v1, rng, density=2600, turn=1.45):
        """Marks of a grinding belt across a blade, all in nearly the same direction."""
        for _ in range(round((y1 - y0) * density)):
            y, v, a, size = rng.uniform(y0, y1), rng.uniform(v0, v1), rng.normal(turn, 0.05), rng.uniform(0.003, 0.012)
            points = [self.dot(y + size * t * math.cos(a), v + size * t * math.sin(a)) for t in (-0.5, 0.5)]
            strength, level = int(rng.uniform(20, 150)), self._level(rng.uniform(0.00002, 0.00012))
            self._draw("bare", lambda pen: pen.line(points, fill=strength, width=1))
            self._draw("depth", lambda pen: pen.line(points, fill=level, width=1))

    def _tint(self):
        self.tint = self.tint or Image.new("RGBA", self.depth.size, (0, 0, 0, 0))
        return self.tint

    def chalk(self, strokes, width, color, rng, strength=0.85):
        """Freehand marks of a wax pencil: strokes are lists of places, the line is grainy and thinner at its ends."""
        mask = Image.new("L", self.depth.size, 0)
        pen = ImageDraw.Draw(mask)
        for stroke in strokes:
            # A round curve through the places
            ends = [stroke[0], *stroke, stroke[-1]]
            for a, b, c, d in zip(ends, ends[1:], ends[2:], ends[3:]):
                for i in range(60):
                    t = i / 60
                    y, v = (0.5 * (2 * b[k] + (c[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * t * t + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * t ** 3) for k in (0, 1))
                    px, py = self.dot(y, v)
                    r = width * SCALE / 2 * rng.uniform(0.75, 1.1)
                    pen.ellipse((px - r, py - r, px + r, py + r), fill=255)
        box = mask.getbbox()
        part = np.asarray(mask.crop(box), "f4") / 255
        grain = Image.fromarray((rng.uniform(0, 1, part.shape) * 255).astype("u1")).filter(ImageFilter.GaussianBlur(1.3))
        grain = np.asarray(grain, "f4") / 255
        grain = np.clip((grain - grain.mean()) / grain.std() * 0.45 + 0.75, 0, 1)
        layer = Image.new("RGBA", mask.size, (*color, 0))
        layer.putalpha(Image.new("L", mask.size, 0))
        layer.paste(Image.merge("RGBA", [*(Image.new("L", part.shape[::-1], c) for c in color), Image.fromarray((part * grain * strength * 255).astype("u1"))]), box[:2])
        self._tint().alpha_composite(layer)

    def gouges(self, count, rng, y=None, v=None, length=(0.003, 0.016), width=(0.00018, 0.0005)):
        """Single deep scratches down to the bare metal: ragged, wide in the middle, each in its own direction."""
        for _ in range(count):
            cy, cv = rng.uniform(*(y or (self.y0, self.y1))), rng.uniform(*(v or (self.low, self.high)))
            a = rng.normal(0.25, 0.75)
            size, wide = rng.uniform(*length) * rng.uniform(0.35, 1), rng.uniform(*width)
            bend, steps = rng.normal(0, 0.35), max(8, int(size * 5000))
            shift = 0.0
            for i in range(steps):
                t = i / (steps - 1)
                shift = shift * 0.8 + rng.normal(0, 0.00004)
                if rng.uniform(0, 1) < 0.1:
                    continue  # jumped over the surface
                b = a + bend * (t - 0.5)
                px, py = self.dot(cy + size * (t - 0.5) * math.cos(b) - shift * math.sin(b), cv + size * (t - 0.5) * math.sin(b) + shift * math.cos(b))
                r = wide * SCALE / 2 * (math.sin(math.pi * (0.06 + 0.88 * t)) ** 0.7) * rng.uniform(0.6, 1.2)
                spot = (px - r, py - r, px + r, py + r)
                ImageDraw.Draw(self.bare).ellipse(spot, fill=int(rng.uniform(170, 255)))
                ImageDraw.Draw(self.depth).ellipse(spot, fill=self._level(0.0001))

    def scratches(self, count, rng, length=(0.002, 0.016), along=0.35):
        """Thin bright lines that come from slings, tables and other weapons."""
        for _ in range(count):
            y, v = rng.uniform(self.y0, self.y1), rng.uniform(self.low, self.high)
            a, size = rng.normal(0, along), rng.uniform(*length) * rng.uniform(0.3, 1)
            bend = rng.normal(0, 0.06)
            points = [self.dot(y + size * t * math.cos(a + bend * t), v + size * t * math.sin(a + bend * t)) for t in (0, 0.35, 0.7, 1)]
            strength = int(30 + 190 * rng.uniform(0, 1) ** 2.2)
            self._draw("bare", lambda pen: pen.line(points, fill=strength, width=int(rng.choice((1, 1, 2)))))
        for _ in range(count // 2):
            # Dents: a bright spot, not quite round
            px, py = self.dot(rng.uniform(self.y0, self.y1), rng.uniform(self.low, self.high))
            r = rng.uniform(1, 4)
            points = [(px + r * rng.uniform(0.5, 1.4) * math.cos(t), py + r * rng.uniform(0.5, 1.4) * math.sin(t)) for t in np.linspace(0, 6.28, 8)[:-1]]
            self._draw("bare", lambda pen: pen.polygon(points, fill=int(rng.uniform(90, 230))))

    def picture(self):
        # Dirt stays where it is deeper than all around, not on the floor of a wide panel.
        around = np.asarray(self.depth.filter(ImageFilter.BoxBlur(0.0009 * SCALE)), "i2")
        dirt = Image.fromarray(np.clip((around - np.asarray(self.depth, "i2")) * 2.2, 0, 255).astype("u1"))
        return Image.merge("RGBA", [self.depth.filter(ImageFilter.GaussianBlur(0.8)), self.paint.filter(ImageFilter.GaussianBlur(0.6)), self.bare, dirt.filter(ImageFilter.GaussianBlur(0.8))])


class Etching:
    """The four sides of one weapon. back is what the player sees above the stock: there y and v are x and z, counted from the middle."""

    def __init__(self, y0, y1, z0, z1, half=0.03, wear=1.0, seed=1, top=(0.0, 1.0), back=(0.05, 0.2)):
        self.left, self.right, self.top = Side("left", y0, y1, z0, z1), Side("right", y0, y1, z0, z1), Side("top", y0, y1, -half, half, *top)
        self.back = Side("back", -half, half, 0.0, z1, *back)
        rng = np.random.default_rng(seed)
        for side in self.sides():
            side.scratches(round((side.y1 - side.y0) * (side.high - side.low) * 5500 * wear), rng)

    def sides(self):
        return self.left, self.right, self.top, self.back
