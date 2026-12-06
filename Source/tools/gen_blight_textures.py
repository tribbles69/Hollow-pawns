"""Draws the blight stain overlays (4.40) and flat placeholder sprites for the blight content.

Usage:  python3 Source/tools/gen_blight_textures.py

Pure Python, like gen_textures.py. The stains are the real art: soft-edged, patchy RGBA tiles drawn over any
cell a blight holds (SectionLayer_Blights), two variants per blight. The other sprites are placeholders until
Source/tools/fetch_blight_art.py swaps in the Higgsfield art; this script never overwrites a sprite that exists,
so re-running it after the fetch is safe. Delete a sprite to regenerate its placeholder.
"""
import math
import os
import random
import struct
import zlib

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def write_png(path, w, h, px):
    """px: list of rows of (r, g, b, a)."""
    raw = b"".join(b"\x00" + bytes(c for p in row for c in p) for row in px)

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)))
        f.write(chunk(b"IDAT", zlib.compress(raw, 9)))
        f.write(chunk(b"IEND", b""))


def value_noise(size, cells, seed):
    """Tileable smooth value noise in 0..1."""
    rnd = random.Random(seed)
    grid = [[rnd.random() for _ in range(cells)] for _ in range(cells)]

    def smooth(t):
        return t * t * (3 - 2 * t)

    out = []
    for y in range(size):
        row = []
        fy = y / size * cells
        y0 = int(fy) % cells
        y1 = (y0 + 1) % cells
        ty = smooth(fy - int(fy))
        for x in range(size):
            fx = x / size * cells
            x0 = int(fx) % cells
            x1 = (x0 + 1) % cells
            tx = smooth(fx - int(fx))
            a = grid[y0][x0] * (1 - tx) + grid[y0][x1] * tx
            b = grid[y1][x0] * (1 - tx) + grid[y1][x1] * tx
            row.append(a * (1 - ty) + b * ty)
        out.append(row)
    return out


def fbm(size, seed):
    layers = [(4, 0.5), (8, 0.3), (16, 0.2)]
    acc = [[0.0] * size for _ in range(size)]
    for i, (cells, weight) in enumerate(layers):
        n = value_noise(size, cells, seed * 31 + i)
        for y in range(size):
            for x in range(size):
                acc[y][x] += n[y][x] * weight
    return acc


def stain(path, seed, colours, coverage, edge_fade=True):
    size = 128
    n = fbm(size, seed)
    detail = value_noise(size, 32, seed + 99)
    px = []
    for y in range(size):
        row = []
        for x in range(size):
            v = n[y][x]
            # Soft edge toward the tile border so neighbouring stains blend instead of showing squares.
            d = max(abs(x - size / 2), abs(y - size / 2)) / (size / 2)
            fade = 1.0 if not edge_fade else max(0.0, min(1.0, (1.08 - d) / 0.3))
            a = max(0.0, min(1.0, (v - (1 - coverage)) / 0.18)) * fade
            t = detail[y][x]
            c0, c1 = colours
            r = int(c0[0] + (c1[0] - c0[0]) * t)
            g = int(c0[1] + (c1[1] - c0[1]) * t)
            b = int(c0[2] + (c1[2] - c0[2]) * t)
            alpha = int(255 * a * (0.55 + 0.35 * t))
            row.append((r, g, b, alpha))
        px.append(row)
    write_png(path, size, size, px)


def vines(path, seed):
    """Knotweed overlay: a few curling green strands with leaves, transparent elsewhere."""
    size = 128
    rnd = random.Random(seed)
    img = [[(0, 0, 0, 0) for _ in range(size)] for _ in range(size)]

    def dot(cx, cy, r, col):
        for y in range(int(cy - r - 1), int(cy + r + 2)):
            for x in range(int(cx - r - 1), int(cx + r + 2)):
                if 0 <= x < size and 0 <= y < size:
                    d = math.hypot(x - cx, y - cy)
                    if d <= r:
                        a = int(col[3] * min(1.0, (r - d) + 0.5))
                        old = img[y][x]
                        if a > old[3]:
                            img[y][x] = (col[0], col[1], col[2], a)

    for _ in range(5):
        x, y = rnd.uniform(10, 118), rnd.uniform(10, 118)
        ang = rnd.uniform(0, math.tau)
        for step in range(60):
            ang += rnd.uniform(-0.35, 0.35)
            x += math.cos(ang) * 2
            y += math.sin(ang) * 2
            if not (4 < x < 124 and 4 < y < 124):
                break
            dot(x, y, 2.2, (70, 95, 40, 220))
            if step % 9 == 4:
                lx, ly = x + math.cos(ang + 1.6) * 5, y + math.sin(ang + 1.6) * 5
                dot(lx, ly, 4.5, (95, 140, 55, 230))
                dot(lx, ly, 2.0, (125, 170, 75, 230))
    write_png(path, size, size, img)


def placeholder(path, w, h, col, shape="blob"):
    if os.path.exists(path):
        return
    px = []
    cx, cy = w / 2, h / 2
    for y in range(h):
        row = []
        for x in range(w):
            if shape == "blob":
                d = math.hypot((x - cx) / (w * 0.4), (y - cy) / (h * 0.4))
                inside = d < 1
                shade = 1 - 0.35 * d
            else:
                inside = 2 <= x < w - 2 and 2 <= y < h - 2
                shade = 1 - 0.25 * ((x + y) % 16 < 2)
            if inside:
                row.append((int(col[0] * shade), int(col[1] * shade), int(col[2] * shade), 255))
            else:
                row.append((0, 0, 0, 0))
        px.append(row)
    write_png(path, w, h, px)


def main():
    blight = os.path.join(ROOT, "Textures", "Things", "Blight")
    stain(os.path.join(blight, "HP_RustStainA.png"), 11, ((120, 50, 25), (175, 95, 45)), 0.55)
    stain(os.path.join(blight, "HP_RustStainB.png"), 12, ((100, 40, 20), (160, 80, 40)), 0.6)
    stain(os.path.join(blight, "HP_ChillStainA.png"), 21, ((185, 215, 235), (245, 252, 255)), 0.6)
    stain(os.path.join(blight, "HP_ChillStainB.png"), 22, ((170, 205, 230), (235, 248, 255)), 0.55)
    vines(os.path.join(blight, "HP_KnotweedStainA.png"), 31)
    vines(os.path.join(blight, "HP_KnotweedStainB.png"), 32)

    t = os.path.join(ROOT, "Textures", "Things")
    sprites = {
        "Building/HP_KnotweedHeart": (128, 128, (80, 110, 50), "blob"),
        "Building/HP_RustHeart": (128, 128, (130, 55, 30), "blob"),
        "Building/HP_CorruptionHeart": (128, 128, (70, 25, 60), "blob"),
        "Building/HP_ChillHeart": (128, 128, (190, 225, 245), "blob"),
        "Building/HP_ContainmentChamber": (320, 320, (85, 95, 110), "box"),
        "Building/HP_ContainmentDesk": (192, 128, (70, 80, 95), "box"),
        "Building/HP_FieldPylon": (64, 102, (110, 150, 190), "box"),
        "Building/HP_CoreComputer": (64, 128, (60, 70, 85), "box"),
        "Building/HP_Permafrost": (64, 64, (190, 220, 240), "box"),
        "Building/HP_WeepingIdol": (128, 154, (90, 85, 95), "blob"),
        "Building/HP_LivingWall": (64, 64, (75, 105, 45), "box"),
        "Building/HP_SnareVines": (64, 64, (85, 120, 55), "blob"),
        "Item/HP_KnotweedShoots": (64, 64, (110, 150, 70), "blob"),
        "Item/HP_KnotCore": (64, 64, (95, 80, 50), "blob"),
        "Item/HP_RustCore": (64, 64, (135, 60, 30), "blob"),
        "Item/HP_CorruptedHeartCore": (64, 64, (80, 25, 65), "blob"),
        "Item/HP_FrostCore": (64, 64, (175, 215, 245), "blob"),
        "Item/HP_RustAlloy": (64, 64, (165, 85, 50), "box"),
        "Item/Equipment/HP_RustCaster": (128, 64, (130, 70, 40), "box"),
        "Item/Equipment/HP_CryoRifle": (128, 64, (140, 180, 210), "box"),
        "Item/Equipment/HP_FrostGrenades": (64, 64, (170, 210, 240), "blob"),
        "Projectile/HP_FrostGrenade": (32, 32, (170, 210, 240), "blob"),
        "Plant/HP_Knotweed": (128, 128, (80, 130, 50), "blob"),
        "Plant/HP_TameKnotweed": (128, 128, (100, 160, 60), "blob"),
        "Building/HP_CrystalHeart": (128, 128, (160, 180, 235), "blob"),
        "Building/HP_MagmaHeart": (128, 128, (230, 110, 40), "blob"),
        "Building/HP_CrystalGrowth": (64, 64, (150, 175, 230), "box"),
        "Building/HP_MagmaFlow": (64, 64, (220, 90, 30), "box"),
        "Building/HP_CrystalLamp": (64, 64, (170, 210, 255), "blob"),
        "Building/HP_GeothermalTap": (128, 128, (95, 90, 85), "box"),
        "Item/HP_CrystalCore": (64, 64, (150, 175, 230), "blob"),
        "Item/HP_MagmaCore": (64, 64, (200, 90, 40), "blob"),
        "Item/HP_CrystalShards": (64, 64, (170, 200, 245), "blob"),
    }
    for name, (w, h, col, shape) in sprites.items():
        placeholder(os.path.join(t, *name.split("/")) + ".png", w, h, col, shape)
    print("done")


if __name__ == "__main__":
    main()
