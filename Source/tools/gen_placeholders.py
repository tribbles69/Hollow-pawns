"""Draws the placeholder sprites for the December 2026 roadmap round (Balti House to the Gnostic ending).

Usage:  pip install cairocffi && python3 Source/tools/gen_placeholders.py [name ...]

Same flat style as gen_textures.py, drawn with cairo. Give sprite names to redraw only those. When a sprite gets real
art, add its name to PAINTED so a re-run doesn't overwrite it.
"""
import math
import os
import random
import sys

import cairocffi as cairo

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "Textures"))
PAINTED = set()

LINE = (45, 38, 36)
STEEL, STEEL_D, STEEL_L = (120, 128, 136), (74, 80, 88), (170, 178, 186)
WOOD, WOOD_D = (134, 96, 62), (96, 66, 42)
BRASS, BRASS_D = (196, 156, 82), (142, 106, 50)
CLAY, CLAY_D = (184, 112, 74), (134, 76, 48)
FLESH, FLESH_D = (205, 160, 138), (150, 100, 88)
STONE, STONE_D = (150, 146, 140), (104, 100, 96)
CYAN, CYAN_P = (120, 220, 230), (205, 246, 250)
GOLD, RED, LEAF = (240, 200, 90), (190, 52, 40), (86, 130, 62)


class Pad:
    """A canvas in 0..w by 0..h units (128 units to a map cell by default)."""

    def __init__(self, w=128, h=128):
        self.w, self.h = w, h
        self.s = cairo.ImageSurface(cairo.FORMAT_ARGB32, w, h)
        self.c = cairo.Context(self.s)
        self.c.set_line_join(cairo.LINE_JOIN_ROUND)
        self.c.set_line_cap(cairo.LINE_CAP_ROUND)

    def _ink(self, rgb, a=1.0):
        self.c.set_source_rgba(rgb[0] / 255, rgb[1] / 255, rgb[2] / 255, a)

    def _paint(self, fill, a, line, lw):
        if fill:
            self._ink(fill, a)
            self.c.fill_preserve()
        if line:
            self._ink(line)
            self.c.set_line_width(lw)
            self.c.stroke_preserve()
        self.c.new_path()

    def poly(self, pts, fill, a=1.0, line=LINE, lw=3):
        self.c.move_to(*pts[0])
        for p in pts[1:]:
            self.c.line_to(*p)
        self.c.close_path()
        self._paint(fill, a, line, lw)

    def rect(self, x, y, w, h, fill, r=4, a=1.0, line=LINE, lw=3):
        r = min(r, w / 2, h / 2)
        c = self.c
        c.new_sub_path()
        c.arc(x + w - r, y + r, r, -math.pi / 2, 0)
        c.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
        c.arc(x + r, y + h - r, r, math.pi / 2, math.pi)
        c.arc(x + r, y + r, r, math.pi, 1.5 * math.pi)
        c.close_path()
        self._paint(fill, a, line, lw)

    def oval(self, x, y, rx, ry, fill, a=1.0, line=LINE, lw=3, rot=0.0):
        c = self.c
        c.save()
        c.translate(x, y)
        c.rotate(rot)
        c.scale(rx, ry)
        c.new_sub_path()
        c.arc(0, 0, 1, 0, 2 * math.pi)
        c.restore()
        self._paint(fill, a, line, lw)

    def line(self, pts, rgb, lw=4, a=1.0):
        self.c.move_to(*pts[0])
        for p in pts[1:]:
            self.c.line_to(*p)
        self._ink(rgb, a)
        self.c.set_line_width(lw)
        self.c.stroke()

    def bar(self, pts, rgb, lw):
        """A thick limb or beam with an outline."""
        self.line(pts, LINE, lw + 6)
        self.line(pts, rgb, lw)

    def curve(self, p0, p1, p2, p3, rgb, lw=4, outline=False):
        for col, w in (((LINE, lw + 6),) if outline else ()) + ((rgb, lw),):
            self.c.move_to(*p0)
            self.c.curve_to(*p1, *p2, *p3)
            self._ink(col)
            self.c.set_line_width(w)
            self.c.stroke()

    def glow(self, x, y, r, rgb, a=0.7):
        g = cairo.RadialGradient(x, y, 0, x, y, r)
        g.add_color_stop_rgba(0, *(v / 255 for v in rgb), a)
        g.add_color_stop_rgba(1, *(v / 255 for v in rgb), 0)
        self.c.set_source(g)
        self.c.arc(x, y, r, 0, 2 * math.pi)
        self.c.fill()

    def save(self, rel):
        path = os.path.join(ROOT, rel + ".png")
        os.makedirs(os.path.dirname(path), exist_ok=True)
        self.s.write_to_png(path)


SPRITES = {}


def sprite(rel, w=128, h=128):
    """Registers a drawing function for a texture path."""
    def deco(fn):
        SPRITES[rel] = (fn, w, h)
        return fn
    return deco


# ---------- the Balti House (4.43) ----------

def plant(kind, seed):
    def draw(p):
        rnd = random.Random(kind + str(seed))
        for _ in range(9):
            x, top = 64 + rnd.uniform(-34, 34), rnd.uniform(18, 60)
            p.curve((64 + rnd.uniform(-8, 8), 118), (64, 90), (x, 80), (x, top), (70, 104, 50), 4)
            if kind == "Turmeric":
                p.oval(x, top + 22, 9, 30, (104, 150, 70), rot=rnd.uniform(-0.5, 0.5), lw=2)
            elif kind == "Chilli":
                p.oval(x, top + 10, 13, 8, LEAF, rot=rnd.uniform(-1, 1), lw=2)
                p.oval(x + rnd.uniform(-12, 12), top + 28, 4, 11, RED, lw=2, rot=rnd.uniform(-0.3, 0.3))
            elif kind == "Coriander":
                for _ in range(3):
                    p.oval(x + rnd.uniform(-12, 12), top + rnd.uniform(-4, 18), 9, 8, (98, 156, 70), lw=2)
            else:
                for i in range(5):
                    p.line([(x, top + 8), (x - 14 + 7 * i, top - 6)], (112, 140, 70), 2)
                    p.oval(x - 14 + 7 * i, top - 7, 4, 3, (226, 206, 196), line=None)
    return draw


for _k in ("Chilli", "Cumin", "Coriander", "Turmeric"):
    for _v in "ABC":
        SPRITES["Things/Plant/HP_%s/HP_%s%s" % (_k, _k, _v)] = (plant(_k, _v), 128, 128)


@sprite("Things/Item/Food/HP_RawChilli")
def _(p):
    for x, y, r in ((46, 60, 0.5), (74, 54, -0.3), (62, 82, 1.0), (88, 80, 0.2)):
        p.oval(x, y, 9, 27, RED, rot=r)
        p.oval(x + 24 * math.sin(r), y - 26 * math.cos(r), 6, 5, LEAF, lw=2)


def heap(col, dark, seed, rx, ry):
    def draw(p):
        rnd = random.Random(seed)
        p.oval(64, 88, 44, 18, dark)
        for _ in range(70):
            t = rnd.random()
            p.oval(64 + rnd.uniform(-38, 38) * (1 - t * 0.7), 92 - 46 * t, rx, ry, rnd.choice((col, dark)), lw=1.5, rot=rnd.uniform(0, 3))
    return draw


SPRITES["Things/Item/Food/HP_RawCumin"] = (heap((168, 130, 80), (120, 88, 52), 1, 6, 2.5), 128, 128)
SPRITES["Things/Item/Food/HP_RawCoriander"] = (heap((190, 160, 100), (142, 118, 66), 2, 4.5, 4.5), 128, 128)
SPRITES["Things/Item/Food/HP_SpiceBlend"] = (heap((206, 110, 40), (160, 66, 28), 3, 3, 3), 128, 128)


@sprite("Things/Item/Food/HP_RawTurmeric")
def _(p):
    p.bar([(34, 80), (94, 60)], (206, 146, 56), 20)
    p.bar([(58, 70), (50, 42)], (206, 146, 56), 13)
    p.bar([(76, 66), (90, 92)], (206, 146, 56), 13)
    p.oval(34, 81, 7, 9, (240, 150, 30), lw=2)
    for x in (52, 66, 80):
        p.line([(x, 82 - (x - 34) / 3), (x - 3, 66 - (x - 34) / 3)], (150, 98, 36), 2)


@sprite("Things/Item/Food/HP_Ghee")
def _(p):
    p.rect(36, 40, 56, 66, (246, 206, 96), 10)
    p.rect(42, 58, 8, 36, (255, 236, 170), 4, line=None)
    p.rect(32, 28, 64, 16, BRASS, 4)


@sprite("Things/Item/Food/HP_Paneer")
def _(p):
    for x, y in ((28, 62), (64, 66), (46, 36)):
        p.poly([(x, y), (x + 20, y - 8), (x + 38, y), (x + 38, y + 24), (x + 18, y + 34), (x, y + 24)], (246, 240, 222))
        p.line([(x, y), (x + 18, y + 9), (x + 38, y)], (206, 196, 170), 2)
        p.line([(x + 18, y + 9), (x + 18, y + 33)], (206, 196, 170), 2)


def dish(food, bits, metal=STEEL, handles=False, seed=0):
    def draw(p):
        rnd = random.Random(seed)
        if handles:
            for x in (14, 114):
                p.oval(x, 66, 9, 8, None, lw=9)
                p.oval(x, 66, 9, 8, None, line=metal, lw=4)
        p.oval(64, 70, 50, 38, metal)
        p.oval(64, 66, 41, 29, food)
        for col, n, rx, ry in bits:
            for _ in range(n):
                a, r = rnd.uniform(0, 6.28), rnd.uniform(0, 0.75)
                p.oval(64 + 38 * r * math.cos(a), 66 + 26 * r * math.sin(a), rx, ry, col, lw=1.5, rot=a)
    return draw


SPRITES["Things/Item/Food/HP_Dal"] = (dish((222, 172, 60), [((240, 206, 110), 14, 4, 3), (LEAF, 6, 5, 2)], seed=1), 128, 128)
SPRITES["Things/Item/Food/HP_TikkaMasala"] = (dish((226, 110, 48), [((206, 150, 96), 7, 11, 8), ((250, 236, 214), 3, 9, 2), (LEAF, 5, 5, 2)], seed=2), 128, 128)
SPRITES["Things/Item/Food/HP_Balti"] = (dish((176, 78, 34), [((130, 72, 44), 7, 10, 7), (RED, 5, 7, 4), (LEAF, 9, 6, 3)], (84, 84, 88), True, 5), 128, 128)


@sprite("Things/Item/Food/HP_Naan")
def _(p):
    p.poly([(64, 14), (92, 34), (106, 72), (92, 104), (62, 114), (32, 102), (22, 74), (38, 34)], (232, 200, 142))
    rnd = random.Random(4)
    for _ in range(12):
        p.oval(64 + rnd.uniform(-28, 28), 72 + rnd.uniform(-32, 32), rnd.uniform(4, 9), rnd.uniform(3, 6), (176, 122, 70), 0.8, None)


@sprite("Things/Building/HP_SpiceMortar")
def _(p):
    p.oval(64, 80, 42, 32, STONE_D)
    p.oval(64, 66, 42, 26, STONE)
    p.oval(64, 66, 30, 17, (180, 92, 34))
    p.bar([(70, 66), (102, 18)], STONE, 15)


@sprite("Things/Building/HP_Tandoor", 256, 256)
def _(p):
    p.oval(128, 140, 104, 98, CLAY_D, lw=5)
    p.oval(128, 126, 96, 86, CLAY, lw=4)
    p.oval(128, 116, 60, 50, CLAY_D, lw=4)
    p.oval(128, 118, 48, 39, (50, 26, 20), lw=3)
    p.glow(128, 124, 46, (255, 150, 50), 1)
    p.glow(128, 124, 24, (255, 230, 140), 0.9)
    p.oval(96, 102, 15, 22, (232, 200, 142), rot=0.4)
    p.rect(108, 196, 40, 26, (50, 26, 20), 10)
    p.glow(128, 210, 18, (255, 140, 40), 0.8)


# ---------- Peebo, galvanic work, holograms (4.42) ----------

@sprite("Things/Building/HP_Alembic")
def _(p):
    p.rect(20, 98, 88, 18, WOOD)
    p.glow(48, 74, 40, CYAN, 0.5)
    p.oval(48, 74, 27, 25, (170, 226, 214))
    p.oval(48, 82, 20, 14, (96, 190, 150), line=None)
    p.rect(40, 24, 16, 30, (200, 232, 228), 4)
    p.curve((48, 22), (74, 6), (92, 30), (92, 66), BRASS, 7, True)
    p.oval(92, 82, 14, 14, (170, 226, 214))


@sprite("Things/Building/HP_GalvanicSlab", 384, 256)
def _(p):
    p.rect(14, 40, 356, 176, STEEL_D, 10, lw=5)
    p.rect(34, 58, 316, 140, STEEL, 8)
    p.rect(60, 84, 264, 88, (98, 104, 112), 6)
    for x in (110, 206, 282):
        p.rect(x, 74, 16, 108, (110, 78, 54), 3)
        p.rect(x - 3, 116, 22, 20, BRASS, 3)
    for y in (22, 234):
        p.oval(44, y, 18, 18, BRASS, lw=4)
        p.oval(44, y, 8, 8, BRASS_D, lw=3)
    p.glow(44, 128, 60, CYAN, 0.6)
    p.line([(44, 40), (58, 78), (36, 104), (54, 146), (38, 176), (44, 216)], CYAN_P, 4)


@sprite("Things/Building/HP_StitchingTable", 384, 128)
def _(p):
    p.rect(8, 16, 368, 98, WOOD_D, 8, lw=4)
    p.rect(20, 26, 344, 78, (188, 178, 158), 6)
    p.oval(120, 66, 54, 22, (120, 32, 30), 0.55, None)
    p.oval(178, 78, 24, 11, (120, 32, 30), 0.45, None)
    p.oval(290, 50, 15, 15, (60, 60, 66))
    p.oval(290, 50, 5, 5, (188, 178, 158), lw=2)
    p.curve((290, 64), (270, 98), (230, 40), (212, 74), (60, 60, 66), 3)
    p.line([(322, 40), (346, 40)], STEEL_L, 6)
    p.line([(322, 58), (346, 58)], STEEL_L, 6)
    p.line([(318, 78), (350, 84)], STEEL_L, 7)


@sprite("Things/Building/HP_HoloMatrix", 384, 384)
def _(p):
    p.rect(20, 20, 344, 344, STEEL_D, 28, lw=6)
    p.rect(42, 42, 300, 300, STEEL, 20, lw=4)
    p.oval(192, 192, 118, 118, (40, 46, 56), lw=5)
    p.glow(192, 192, 116, CYAN, 0.9)
    for r in (96, 66, 36):
        p.oval(192, 192, r, r, None, line=CYAN_P, lw=3)
    for k in range(6):
        a = k * math.pi / 3
        p.line([(192 + 40 * math.cos(a), 192 + 40 * math.sin(a)), (192 + 92 * math.cos(a), 192 + 92 * math.sin(a))], CYAN_P, 3, 0.7)
    for x in (66, 318):
        for y in (66, 318):
            p.oval(x, y, 13, 13, BRASS)


@sprite("Things/Building/HP_HoloEmitter")
def _(p):
    p.oval(64, 64, 46, 46, STEEL_D)
    p.oval(64, 64, 34, 34, STEEL)
    p.glow(64, 64, 40, CYAN, 0.9)
    p.oval(64, 64, 15, 15, CYAN_P)


@sprite("Things/Item/HP_MobileEmitter")
def _(p):
    p.poly([(28, 54), (48, 40), (92, 44), (104, 66), (88, 88), (40, 86)], STEEL_D)
    p.poly([(40, 58), (54, 50), (86, 54), (92, 66), (82, 78), (48, 76)], STEEL_L, lw=2)
    p.glow(66, 64, 30, CYAN, 0.9)
    p.oval(66, 64, 9, 8, CYAN_P, lw=2)


@sprite("Things/Item/Parts/HP_PartTorso")
def _(p):
    p.poly([(36, 22), (92, 22), (104, 40), (90, 66), (88, 106), (40, 106), (38, 66), (24, 40)], FLESH)
    p.line([(64, 34), (64, 92)], FLESH_D, 3)
    for y in (46, 60, 74, 88):
        p.line([(57, y), (71, y)], LINE, 2)


@sprite("Things/Item/Parts/HP_PartArm")
def _(p):
    p.bar([(28, 34), (66, 58), (92, 92)], FLESH, 19)
    for dx, dy in ((14, 2), (10, 12), (2, 17)):
        p.bar([(92, 92), (92 + dx, 92 + dy)], FLESH, 6)
    p.oval(27, 33, 8, 11, (150, 40, 36), rot=-0.9)


@sprite("Things/Item/Parts/HP_PartLeg")
def _(p):
    p.bar([(40, 24), (58, 64), (54, 104)], FLESH, 24)
    p.bar([(54, 106), (84, 108)], FLESH, 15)
    p.oval(39, 22, 14, 8, (150, 40, 36), rot=-0.3)


@sprite("Things/Item/Parts/HP_PartOrgans")
def _(p):
    p.rect(26, 34, 76, 72, (206, 226, 222), 10, 0.75)
    p.oval(50, 68, 17, 22, (170, 60, 56))
    p.oval(80, 62, 14, 18, (196, 112, 104))
    p.oval(70, 90, 20, 9, (140, 60, 70))
    p.rect(22, 24, 84, 14, STEEL, 4)


@sprite("Things/Item/Parts/HP_PartBrain")
def _(p):
    p.oval(64, 64, 42, 33, (216, 160, 160))
    p.line([(64, 33), (62, 96)], FLESH_D, 3)
    for s in (-1, 1):
        for y in (48, 62, 78):
            p.curve((64 + s * 8, y), (64 + s * 18, y - 12), (64 + s * 22, y + 12), (64 + s * 34, y), FLESH_D, 3)


@sprite("Things/Item/Parts/HP_StitchedBody")
def _(p):
    p.bar([(44, 52), (20, 84)], (170, 178, 150), 13)
    p.bar([(84, 52), (108, 84)], FLESH, 13)
    p.bar([(54, 86), (50, 118)], FLESH, 14)
    p.bar([(74, 86), (80, 118)], (170, 178, 150), 14)
    p.rect(40, 42, 48, 50, (190, 170, 146), 10)
    p.oval(64, 26, 17, 18, (176, 184, 156))
    p.line([(64, 44), (64, 90)], LINE, 2)
    for y in (52, 64, 76, 86):
        p.line([(57, y), (71, y)], LINE, 2)
    p.line([(52, 18), (76, 22)], LINE, 2)


def peebo(face):
    """A little homunculus: big head, big eyes, pale so its good or bad colour tints it."""
    def draw(p):
        pale, dark = (232, 236, 226), (186, 192, 180)
        side = face == "east"
        p.bar([(54, 96), (50, 118)], dark, 8)
        p.bar([(74, 96), (78, 118)], dark, 8)
        p.oval(64, 90, 19, 20, pale)
        p.bar([(48, 84), (36, 98)], pale, 6)
        p.bar([(80, 84), (92, 98)], pale, 6)
        for s in ((-1,) if side else (-1, 1)):
            p.poly([(64 + s * 30, 36), (64 + s * 52, 24), (64 + s * 34, 54)], dark)
        p.oval(64, 46, 35, 31, pale)
        if face != "north":
            for x in ((78,) if side else (50, 78)):
                p.oval(x, 50, 9, 11, (30, 28, 34), lw=2)
                p.oval(x + 3, 46, 3, 3, (255, 255, 255), line=None)
            p.line([(74, 66), (88, 64)] if side else [(56, 68), (64, 71), (72, 68)], LINE, 3)
    return draw


for _f in ("north", "east", "south"):
    SPRITES["Things/Pawn/HP_Peebo/HP_Peebo_" + _f] = (peebo(_f), 128, 128)


# ---------- executions and the brazier (4.45) ----------

@sprite("Things/Building/HP_Guillotine", 205, 307)
def _(p):
    p.rect(62, 150, 82, 146, WOOD, 6, lw=4)
    for y in (186, 222, 258):
        p.line([(66, y), (140, y)], WOOD_D, 3)
    p.rect(40, 14, 18, 176, WOOD_D, 3, lw=4)
    p.rect(148, 14, 18, 176, WOOD_D, 3, lw=4)
    p.rect(32, 8, 142, 18, WOOD, 3, lw=4)
    p.poly([(60, 44), (146, 44), (146, 72), (60, 100)], STEEL_L, lw=4)
    p.rect(60, 34, 86, 14, STEEL_D, 2)
    p.rect(56, 140, 94, 26, WOOD, 3, lw=4)
    p.oval(103, 153, 14, 10, (40, 28, 24))


@sprite("Things/Building/HP_Gallows", 230, 333)
def _(p):
    p.rect(22, 230, 186, 90, WOOD, 6, lw=4)
    for x in (68, 114, 160):
        p.line([(x, 234), (x, 316)], WOOD_D, 3)
    p.rect(84, 246, 62, 56, WOOD_D, 3)
    p.rect(34, 20, 20, 226, WOOD_D, 3, lw=4)
    p.rect(26, 12, 126, 20, WOOD, 3, lw=4)
    p.bar([(54, 78), (98, 32)], WOOD_D, 9)
    p.line([(115, 32), (115, 100)], (206, 180, 130), 5)
    p.oval(115, 118, 14, 19, None, line=(206, 180, 130), lw=6)


@sprite("Things/Building/HP_Cross", 282, 333)
def _(p):
    p.oval(141, 312, 48, 14, (92, 72, 54), lw=3)
    p.rect(126, 14, 30, 300, WOOD, 4, lw=4)
    p.rect(26, 76, 230, 28, WOOD, 4, lw=4)
    p.line([(136, 24), (138, 296)], WOOD_D, 3)
    p.line([(36, 88), (246, 92)], WOOD_D, 3)
    p.rect(124, 74, 34, 32, WOOD_D, 3)
    p.rect(120, 256, 42, 12, WOOD_D, 3)


@sprite("Things/Building/HP_Stocks", 205, 205)
def _(p):
    p.rect(26, 60, 18, 136, WOOD_D, 3, lw=4)
    p.rect(161, 60, 18, 136, WOOD_D, 3, lw=4)
    p.rect(14, 58, 177, 32, WOOD, 5, lw=4)
    p.rect(14, 92, 177, 32, WOOD, 5, lw=4)
    p.oval(102, 91, 20, 20, (40, 28, 24))
    for x in (54, 151):
        p.oval(x, 91, 10, 10, (40, 28, 24))
    p.rect(178, 80, 16, 22, STEEL, 3)


@sprite("Things/Building/HP_ChemfuelBrazier")
def _(p):
    p.line([(40, 82), (28, 118)], LINE, 9)
    p.line([(88, 82), (100, 118)], LINE, 9)
    p.rect(54, 86, 20, 26, (180, 60, 40), 4)
    p.poly([(20, 58), (108, 58), (92, 90), (36, 90)], STEEL_D)
    p.oval(64, 58, 44, 13, (60, 34, 26))


# ---------- the Gnostic ending (4.46) ----------

@sprite("Things/Building/HP_SphereGate", 384, 384)
def _(p):
    p.oval(192, 192, 176, 176, STONE_D, lw=6)
    p.oval(192, 192, 160, 160, STONE, lw=4)
    p.oval(192, 192, 118, 118, (28, 24, 44), lw=5)
    p.glow(192, 192, 116, (150, 120, 230), 0.9)
    p.glow(192, 192, 46, (255, 240, 200), 1)
    for k in range(7):
        a = -math.pi / 2 + k * 2 * math.pi / 7
        p.oval(192 + 139 * math.cos(a), 192 + 139 * math.sin(a), 15, 15, GOLD, lw=4)


@sprite("Things/Building/HP_BridalChamber", 640, 640)
def _(p):
    p.rect(24, 24, 592, 592, STONE_D, 40, lw=8)
    p.rect(56, 56, 528, 528, (216, 206, 190), 28, lw=5)
    p.oval(320, 320, 210, 210, (238, 230, 214), line=GOLD, lw=8)
    for k in range(8):
        a = math.pi / 8 + k * math.pi / 4
        x, y = 320 + 210 * math.cos(a), 320 + 210 * math.sin(a)
        p.oval(x, y, 30, 30, (232, 226, 216), lw=5)
        p.oval(x, y, 14, 14, GOLD, lw=3)
    p.glow(320, 320, 200, (255, 236, 170), 0.95)
    p.rect(258, 226, 124, 188, (168, 50, 58), 14, lw=5)
    p.rect(270, 240, 100, 40, (244, 238, 226), 10)
    p.oval(320, 340, 26, 26, None, line=GOLD, lw=7)


@sprite("Things/Item/HP_Seal")
def _(p):
    p.glow(64, 64, 62, (255, 255, 255), 0.5)
    p.oval(64, 64, 42, 42, (214, 214, 214), lw=4)
    p.oval(64, 64, 32, 32, None, line=(120, 120, 120), lw=3)
    pts = [(64 + 26 * math.cos(-math.pi / 2 + k * 6 * math.pi / 7), 64 + 26 * math.sin(-math.pi / 2 + k * 6 * math.pi / 7)) for k in range(7)]
    p.poly(pts, None, line=(90, 90, 90), lw=2.5)


def archon(face):
    """A robed ruler with a beast's head and a halo. Pale: each ruler tints it."""
    def draw(p):
        pale, dark = (226, 222, 214), (170, 164, 156)
        cx = 128
        p.oval(cx, 66, 56, 56, None, line=(250, 236, 180), lw=6)
        p.poly([(cx - 30, 92), (cx + 30, 92), (cx + 66, 236), (cx - 66, 236)], pale, lw=5)
        p.line([(cx - 14, 120), (cx - 28, 230)], dark, 5)
        p.line([(cx + 14, 120), (cx + 28, 230)], dark, 5)
        p.poly([(cx - 34, 94), (cx - 70, 176), (cx - 46, 186), (cx - 20, 124)], dark, lw=4)
        p.poly([(cx + 34, 94), (cx + 70, 176), (cx + 46, 186), (cx + 20, 124)], dark, lw=4)
        for s in (-1, 1):
            p.poly([(cx + s * 12, 46), (cx + s * 30, 18), (cx + s * 32, 58)], dark, lw=4)
        p.oval(cx, 66, 32, 34, pale, lw=5)
        if face == "east":
            p.poly([(cx + 18, 62), (cx + 56, 80), (cx + 20, 92)], dark, lw=4)
            p.oval(cx + 14, 60, 6, 6, (255, 220, 110), lw=3)
        elif face == "south":
            p.poly([(cx - 14, 74), (cx + 14, 74), (cx, 104)], dark, lw=4)
            p.oval(cx - 14, 60, 6, 6, (255, 220, 110), lw=3)
            p.oval(cx + 14, 60, 6, 6, (255, 220, 110), lw=3)
    return draw


def lion_serpent(face):
    """Yaldabaoth: a lion's face on a serpent's body."""
    def draw(p):
        scale, belly = (104, 132, 96), (190, 190, 130)
        for a in ((70, 214), (128, 226), (186, 210)):
            p.oval(a[0], a[1], 56, 24, scale, lw=5)
        for x in range(40, 220, 22):
            p.line([(x, 206), (x + 8, 222)], (74, 98, 70), 4)
        p.bar([(170, 200), (178, 160), (140, 134), (128, 96)], scale, 40)
        if face != "north":
            p.line([(168, 196), (172, 162), (138, 138), (128, 100)], belly, 14)
        cx = 128
        for k in range(16):
            a = k * math.pi / 8
            p.poly([(cx + 38 * math.cos(a - 0.22), 70 + 38 * math.sin(a - 0.22)), (cx + 66 * math.cos(a), 70 + 62 * math.sin(a)),
                    (cx + 38 * math.cos(a + 0.22), 70 + 38 * math.sin(a + 0.22))], (226, 150, 50), lw=3)
        p.oval(cx, 70, 40, 38, (236, 186, 96) if face != "north" else (206, 134, 46), lw=5)
        if face != "north":
            dx = 14 if face == "east" else 0
            for x in ((cx + 18,) if face == "east" else (cx - 16, cx + 16)):
                p.glow(x, 60, 20, (255, 80, 30), 0.8)
                p.oval(x, 60, 7, 6, (255, 240, 170), lw=3)
            p.oval(cx + dx, 86, 18, 13, (250, 222, 160), lw=3)
            p.poly([(cx + dx - 7, 76), (cx + dx + 7, 76), (cx + dx, 84)], (90, 50, 40), lw=2)
    return draw


for _f in ("north", "east", "south"):
    SPRITES["Things/Pawn/HP_Archon/HP_Archon_" + _f] = (archon(_f), 256, 256)
    SPRITES["Things/Pawn/HP_LionSerpent/HP_LionSerpent_" + _f] = (lion_serpent(_f), 256, 256)


@sprite("UI/Icons/HP_Spheres")
def _(p):
    for r, a in ((56, 0.35), (47, 0.45), (38, 0.6), (29, 0.75), (20, 0.9)):
        p.c.set_source_rgba(0.95, 0.88, 0.6, a)
        p.c.set_line_width(3)
        p.c.arc(64, 64, r, 0, 2 * math.pi)
        p.c.stroke()
    p.oval(64, 64, 10, 10, (255, 244, 200), line=None)


@sprite("UI/Icons/HP_Hologram")
def _(p):
    p.glow(64, 64, 62, CYAN, 0.6)
    p.oval(64, 36, 17, 18, CYAN_P, 0.85, None)
    p.rect(38, 58, 52, 52, CYAN_P, 16, 0.85, None)
    for y in range(20, 116, 9):
        p.line([(30, y), (98, y)], (40, 110, 130), 2, 0.55)


# ---------- the war organ and crescendo bomb (4.38) ----------

@sprite("Things/Building/HP_WarOrgan_Base", 256, 256)
def _(p):
    p.rect(24, 24, 208, 208, STEEL_D, 24, lw=6)
    p.oval(128, 128, 82, 82, STEEL, lw=5)
    p.oval(128, 128, 56, 56, STEEL_D, lw=4)
    for x in (48, 208):
        for y in (48, 208):
            p.oval(x, y, 9, 9, BRASS)


@sprite("Things/Building/HP_WarOrgan_Top", 256, 256)
def _(p):
    # Turret tops are drawn pointing up.
    p.rect(66, 118, 124, 88, WOOD, 12, lw=5)
    for i, top in enumerate((66, 40, 22, 40, 66)):
        x = 66 + i * 25
        p.rect(x, top, 22, 122 - top + 14, BRASS, 6, lw=4)
        p.rect(x + 5, top + 8, 5, 100 - top, (236, 206, 140), 2, line=None)
        p.oval(x + 11, top + 4, 11, 5, (60, 40, 24), lw=3)
    p.glow(128, 168, 34, CYAN, 0.8)
    p.oval(128, 168, 13, 13, CYAN_P)


@sprite("Things/Item/Equipment/HP_CrescendoBomb")
def _(p):
    p.oval(64, 76, 36, 36, BRASS, lw=4)
    p.oval(52, 64, 10, 8, (240, 214, 150), line=None)
    p.line([(30, 80), (98, 80)], BRASS_D, 6)
    p.glow(64, 80, 22, CYAN, 0.9)
    p.oval(64, 80, 8, 8, CYAN_P, lw=2)
    p.line([(64, 40), (64, 28)], LINE, 9)
    p.line([(64, 40), (64, 28)], STEEL_L, 4)
    p.line([(50, 6), (50, 24), (78, 24), (78, 6)], LINE, 10)
    p.line([(50, 6), (50, 24), (78, 24), (78, 6)], STEEL_L, 5)


def main(only):
    n = 0
    for rel, (fn, w, h) in SPRITES.items():
        name = os.path.basename(rel)
        if name in PAINTED or (only and name not in only):
            continue
        p = Pad(w, h)
        fn(p)
        p.save(rel)
        n += 1
    print("drew", n, "sprites")


if __name__ == "__main__":
    main(set(sys.argv[1:]))
