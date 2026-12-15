# Art/Sandbox/Scripts/build_2d_pixel_art.py
# Python 3.13 | Deterministic, dependency-free pixel-art production kit.
# Regular Python: python build_2d_pixel_art.py "I:\path\to\repository"
# Blender: blender.exe --background --python build_2d_pixel_art.py -- "<repo_root>"
#
# All generated files stay inside Art/Sandbox/Review/2D.
# Source supplied for review. Execution and pixel QA occur when this script runs.

import json
import math
import os
import random
import struct
import sys
import zlib
from pathlib import Path


# ---------------------------------------------------------------------------
# Configuration and art direction
# ---------------------------------------------------------------------------

def repository_root():
    args = sys.argv
    if "--" in args:
        args = args[args.index("--") + 1:]
    else:
        args = args[1:]
    return Path(args[0] if args else os.getcwd()).expanduser().resolve()


ROOT = repository_root()
OUT = ROOT / "Art" / "Sandbox" / "Review" / "2D"
SPRITES = OUT / "sprites"
SHEETS = OUT / "sheets"
REVIEW = OUT / "review"
ASE = OUT / "aseprite"

PATHS = (
    "conventional", "mechanical", "psionic",
    "genetic", "digital", "ecological",
)
KINDS = ("hall", "house", "barracks", "harbor", "monolith", "launchpad")
UNITS = (
    "civilian", "settler", "warrior", "mech", "psion",
    "biobeast", "drone", "guardian", "deer", "wolf",
)
PROPS = (
    "tree_oak", "tree_pine", "tree_snow", "tree_palm", "tree_eco",
    "volcano", "ore_stone", "ore_iron", "ore_gold", "ore_crystal",
    "ruins", "farmland",
)
SEED = 6122026
CLEAR = (0, 0, 0, 0)
WHITE = (255, 255, 255, 255)
CACHE = {}


def color(value):
    if isinstance(value, tuple):
        return value
    if value not in CACHE:
        s = value.lstrip("#")
        if len(s) not in (6, 8):
            raise ValueError(f"Invalid color {value!r}")
        CACHE[value] = tuple(bytes.fromhex(s + ("ff" if len(s) == 6 else "")))
    return CACHE[value]


def blend(a, b, amount):
    a, b = color(a), color(b)
    return tuple(round(x + (y - x) * amount) for x, y in zip(a, b))


def palette(*values):
    return tuple(map(color, values))


# Ink, deep shade, principal material, lit material, secondary material,
# signature, emissive highlight, contrasting accent, fine trim.
PAL = {
    "conventional": palette(
        "26160c", "75432a", "e8cfa0", "fff0c9", "c4a26d",
        "c84b36", "ff9770", "f0b840", "8c2e2b"),
    "mechanical": palette(
        "141923", "30394c", "58667a", "a3b8c9", "3e4859",
        "c98830", "ffe066", "ff7b1a", "68778c"),
    "psionic": palette(
        "200c38", "67428d", "f5f0e6", "fffdf4", "d8ccb8",
        "b84dff", "f0b8ff", "f2c44d", "863bc9"),
    "genetic": palette(
        "0f2418", "362245", "543866", "a17caa", "765087",
        "34c759", "7eff78", "ff4da6", "ead8ae"),
    "digital": palette(
        "091224", "101c35", "182947", "405f87", "253e66",
        "2ce8ff", "c4ffff", "7d6bff", "107baf"),
    "ecological": palette(
        "132b16", "52301a", "7a4b2a", "c39152", "a36a37",
        "38b848", "8af05e", "ff9ec7", "fff078"),
}

SWATCH = palette("e55b3e", "ff9b32", "d789ff", "ff579e", "2ce8ff", "89e95b")
OAK_INK = color("193824")
STONE_INK = color("293044")
WATER_INK = color("123c55")
SHADOW = (22, 29, 41, 105)
GOLD = color("ffda69")
BONE = color("f2e0b5")


# ---------------------------------------------------------------------------
# Lossless PNG codec. RGBA8, non-interlaced, filter type zero.
# ---------------------------------------------------------------------------

def write_png(path, w, h, rgba_bytes):
    path = Path(path)
    if not isinstance(w, int) or not isinstance(h, int) or w < 1 or h < 1:
        raise ValueError("PNG dimensions must be positive integers")
    data = bytes(rgba_bytes)
    if len(data) != w * h * 4:
        raise ValueError(f"RGBA buffer has {len(data)} bytes, expected {w*h*4}")

    def chunk(tag, payload):
        body = tag + payload
        return (struct.pack(">I", len(payload)) + body
                + struct.pack(">I", zlib.crc32(body) & 0xffffffff))

    stride = w * 4
    rows = b"".join(b"\0" + data[i:i + stride]
                    for i in range(0, len(data), stride))
    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    stream = zlib.compress(rows, 9)
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("wb") as handle:
        handle.write(b"\x89PNG\r\n\x1a\n")
        handle.write(chunk(b"IHDR", ihdr))
        for start in range(0, len(stream), 65536):
            handle.write(chunk(b"IDAT", stream[start:start + 65536]))
        handle.write(chunk(b"IEND", b""))


def read_generated_png(path):
    data = Path(path).read_bytes()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError(f"Invalid PNG signature in {path}")
    pos, stream, finished = 8, bytearray(), False
    w = h = 0
    while pos + 12 <= len(data):
        n = struct.unpack_from(">I", data, pos)[0]
        tag = data[pos + 4:pos + 8]
        end = pos + 8 + n
        body = data[pos + 8:end]
        crc = struct.unpack_from(">I", data, end)[0]
        if zlib.crc32(tag + body) & 0xffffffff != crc:
            raise ValueError(f"PNG CRC failure in {path}")
        pos = end + 4
        if tag == b"IHDR":
            w, h, depth, mode, comp, filt, interlace = struct.unpack(">IIBBBBB", body)
            if (depth, mode, comp, filt, interlace) != (8, 6, 0, 0, 0):
                raise ValueError("Expected non-interlaced RGBA8")
        elif tag == b"IDAT":
            stream.extend(body)
        elif tag == b"IEND":
            finished = True
            break
    raw = zlib.decompress(stream)
    stride = 1 + w * 4
    if not finished or len(raw) != stride * h or pos != len(data):
        raise ValueError(f"Incomplete PNG in {path}")
    if any(raw[y * stride] != 0 for y in range(h)):
        raise ValueError("Unexpected scanline filter")
    pixels = b"".join(raw[y*stride + 1:(y+1)*stride] for y in range(h))
    return w, h, pixels


# ---------------------------------------------------------------------------
# Integer rasterizer
# ---------------------------------------------------------------------------

class Canvas:
    def __init__(self, w, h, fill=CLEAR):
        self.w, self.h = w, h
        self.data = [color(fill)] * (w * h)

    def get(self, x, y):
        if 0 <= x < self.w and 0 <= y < self.h:
            return self.data[y * self.w + x]
        return CLEAR

    def px(self, x, y, c):
        if 0 <= x < self.w and 0 <= y < self.h:
            self.data[y * self.w + x] = color(c)

    def rect(self, x, y, w, h, c):
        x0, x1 = max(0, x), min(self.w, x + w)
        y0, y1 = max(0, y), min(self.h, y + h)
        if x0 >= x1 or y0 >= y1:
            return
        row = [color(c)] * (x1 - x0)
        for j in range(y0, y1):
            self.data[j*self.w+x0:j*self.w+x1] = row

    def line(self, x0, y0, x1, y1, c):
        dx, dy = abs(x1-x0), -abs(y1-y0)
        sx, sy = (1 if x0 < x1 else -1), (1 if y0 < y1 else -1)
        err = dx + dy
        while True:
            self.px(x0, y0, c)
            if x0 == x1 and y0 == y1:
                break
            e = 2 * err
            if e >= dy:
                err += dy
                x0 += sx
            if e <= dx:
                err += dx
                y0 += sy

    def stroke(self, points, c):
        for a, b in zip(points, points[1:]):
            self.line(*a, *b, c)

    def ellipse(self, x, y, rx, ry, c):
        if rx < 0 or ry < 0:
            return
        if ry == 0:
            self.rect(x-rx, y, rx*2+1, 1, c)
            return
        for j in range(-ry, ry+1):
            span = int(rx * math.sqrt(max(0, 1 - (j / ry) ** 2)) + 0.35)
            self.rect(x-span, y+j, 2*span+1, 1, c)

    def disc(self, x, y, r, c):
        self.ellipse(x, y, r, r, c)

    def poly(self, points, c):
        if len(points) < 3:
            return
        edges = list(zip(points, points[1:] + points[:1]))
        for y in range(min(p[1] for p in points), max(p[1] for p in points)+1):
            xs = []
            for (ax, ay), (bx, by) in edges:
                if min(ay, by) <= y < max(ay, by):
                    xs.append(ax + (y-ay) * (bx-ax) / (by-ay))
            xs.sort()
            for a, b in zip(xs[::2], xs[1::2]):
                lo, hi = math.ceil(a), math.floor(b)
                self.rect(lo, y, hi-lo+1, 1, c)
        for a, b in edges:
            self.line(*a, *b, c)

    def outline(self, ink):
        mask = {(i % self.w, i // self.w)
                for i, p in enumerate(self.data) if p[3] == 255}
        for x, y in mask:
            for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                if (x+dx, y+dy) not in mask:
                    self.px(x+dx, y+dy, ink)
        return self

    def shade_bevel(self, x, y, w, h, mid, light, dark):
        self.rect(x, y, w, h, mid)
        self.rect(x, y, w, 1, light)
        self.rect(x, y, 1, h, light)
        self.rect(x+w-1, y+1, 1, h-1, dark)
        self.rect(x+1, y+h-1, w-1, 1, dark)

    def blit(self, src, x, y):
        for j in range(max(0, -y), min(src.h, self.h-y)):
            for i in range(max(0, -x), min(src.w, self.w-x)):
                p = src.data[j*src.w+i]
                if p[3] == 0:
                    continue
                k = (y+j)*self.w+x+i
                dst = self.data[k]
                if p[3] == 255 or dst[3] == 0:
                    self.data[k] = p
                else:
                    a, b = p[3], dst[3] * (255-p[3]) / 255
                    self.data[k] = tuple(round((p[q]*a+dst[q]*b)/(a+b))
                                         for q in range(3)) + (round(a+b),)
        return self

    def scale_nn(self, factor):
        if not isinstance(factor, int) or factor < 1:
            raise ValueError("Nearest-neighbor scale must be a positive integer")
        dst = Canvas(self.w*factor, self.h*factor)
        data = []
        for y in range(self.h):
            row = [p for p in self.data[y*self.w:(y+1)*self.w]
                   for _ in range(factor)]
            data.extend(row * factor)
        dst.data = data
        return dst

    def draw_text_5x7(self, x, y, text, c, scale=1):
        for char in text.upper():
            bits = FONT.get(char, FONT["?"])
            for row in range(7):
                for col in range(5):
                    if bits[row] & (16 >> col):
                        self.rect(x+col*scale, y+row*scale, scale, scale, c)
            x += 6 * scale

    def raw(self):
        return b"".join(map(bytes, self.data))

    def save(self, path):
        write_png(path, self.w, self.h, self.raw())


FONT = {
    "A": (14,17,17,31,17,17,17), "B": (30,17,17,30,17,17,30),
    "C": (15,16,16,16,16,16,15), "D": (30,17,17,17,17,17,30),
    "E": (31,16,16,30,16,16,31), "F": (31,16,16,30,16,16,16),
    "G": (15,16,16,23,17,17,15), "H": (17,17,17,31,17,17,17),
    "I": (31,4,4,4,4,4,31), "J": (7,2,2,2,18,18,12),
    "K": (17,18,20,24,20,18,17), "L": (16,16,16,16,16,16,31),
    "M": (17,27,21,21,17,17,17), "N": (17,25,21,19,17,17,17),
    "O": (14,17,17,17,17,17,14), "P": (30,17,17,30,16,16,16),
    "Q": (14,17,17,17,21,18,13), "R": (30,17,17,30,20,18,17),
    "S": (15,16,16,14,1,1,30), "T": (31,4,4,4,4,4,4),
    "U": (17,17,17,17,17,17,14), "V": (17,17,17,17,17,10,4),
    "W": (17,17,17,21,21,21,10), "X": (17,17,10,4,10,17,17),
    "Y": (17,17,10,4,4,4,4), "Z": (31,1,2,4,8,16,31),
    "0": (14,17,19,21,25,17,14), "1": (4,12,4,4,4,4,14),
    "2": (14,17,1,2,4,8,31), "3": (30,1,1,14,1,1,30),
    "4": (2,6,10,18,31,2,2), "5": (31,16,16,30,1,1,30),
    "6": (14,16,16,30,17,17,14), "7": (31,1,2,4,8,8,8),
    "8": (14,17,17,14,17,17,14), "9": (14,17,17,15,1,1,14),
    " ": (0,0,0,0,0,0,0), "-": (0,0,0,31,0,0,0),
    "/": (1,1,2,4,8,16,16), ".": (0,0,0,0,0,12,12),
    ":": (0,4,4,0,4,4,0), "+": (0,4,4,31,4,4,0),
    "?": (14,17,1,2,4,0,4), "_": (0,0,0,0,0,0,31),
}


def centered(c, x, y, text, tint, scale=1):
    c.draw_text_5x7(x-(len(text)*6-1)*scale//2, y, text, tint, scale)


# ---------------------------------------------------------------------------
# Shared pixel motifs
# ---------------------------------------------------------------------------

def finish(c, ink, radius=None):
    c.outline(ink)
    radius = radius if radius is not None else c.w//3
    for x in range(c.w//2-radius, c.w//2+radius+1):
        if c.get(x, c.h-2)[3] == 0:
            c.px(x, c.h-2, SHADOW)
    return c


def diamond(c, x, y, rx, ry, base, light, shade):
    c.poly([(x,y-ry),(x+rx,y),(x,y+ry),(x-rx,y)], base)
    c.poly([(x,y-ry),(x-rx,y),(x,y+ry)], light)
    c.line(x, y+ry, x+rx, y, shade)
    c.px(x, y-ry, WHITE)


def crystal(c, x, top, bottom, width, p):
    ink, dark, _, _, _, sig, glow, _, trim = p
    middle = top + (bottom-top)*2//3
    c.poly([(x,top),(x+width,middle),(x,bottom),(x-width,middle)], sig)
    c.poly([(x,top),(x-width,middle),(x-1,bottom-1)], glow)
    c.poly([(x+width,middle),(x,bottom),(x,middle+1)], trim)
    c.line(x, top+2, x, middle, sig)
    c.line(x-width+1, middle, x, bottom-1, dark)
    c.px(x, top+1, WHITE)
    if width >= 3:
        c.line(x+1, top+4, x+width-1, middle-1, glow)


def flag(c, x, y, height, fabric=GOLD):
    c.line(x, y, x, y+height, "75432a")
    c.poly([(x+1,y),(x+5,y+1),(x+4,y+2),(x+5,y+3),(x+1,y+2)], fabric)
    c.line(x+1, y, x+3, y, "fff2a2")
    c.px(x+4, y+2, "cf7626")


def gear(c, x, y, r, p):
    ink, dark, _, _, _, brass, hot, orange, _ = p
    for i in range(8):
        a = i*math.pi/4
        xx, yy = x+round(r*math.cos(a)), y+round(r*math.sin(a))
        c.rect(xx-1, yy-1, 3, 3, brass)
    c.disc(x, y, r-1, brass)
    c.disc(x, y, max(1, r-3), ink)
    for dx, dy in ((-1,-1),(0,-1),(-1,0)):
        c.px(x+dx*(r-1), y+dy*(r-1), hot)
    c.disc(x, y, max(0, r-4), orange)
    c.px(x, y, hot)


def foliage(c, x, y, rx, ry, scheme=None):
    deep, mid, lit, tip = scheme or palette("17623b","259445","38b848","8af05e")
    c.ellipse(x, y, rx, ry, deep)
    c.ellipse(x-1, y-1, max(1,rx-1), max(1,ry-1), mid)
    c.ellipse(x-rx//3, y-ry//2, max(1,rx//2), max(1,ry//2), lit)
    c.line(x-rx//2, y-ry+1, x-1, y-ry+1, tip)
    c.px(x+rx//2, y, lit)
    c.px(x+1, y-ry+1, tip)


def blossom(c, x, y):
    c.line(x-1, y, x+1, y, "ff9ec7")
    c.line(x, y-1, x, y+1, "ff78af")
    c.px(x, y, "fff078")


def arch(c, x, bottom, height, p):
    ink, dark, mid, light, shade, sig, glow, accent, trim = p
    y = bottom-height
    c.rect(x-2, y+1, 5, height, ink)
    c.rect(x-1, y, 3, height+1, ink)
    c.rect(x-1, y+2, 3, height-1, dark)
    c.line(x-2, y+1, x-1, y, light)
    c.px(x+1, bottom-1, accent)


def pier(c, p, y):
    ink, dark, mid, light, shade, sig, glow, accent, trim = p
    for x in (3,7,16,20):
        c.rect(x, y-2, 2, 5, dark)
        c.px(x, y+1, light)
    c.shade_bevel(2, y-2, 20, 3, shade, light, dark)
    for x in range(4, 21, 3):
        c.px(x, y-1, ink)
    c.line(5, y+2, 8, y+2, "9edcdd")
    c.line(14, y+2, 18, y+2, "6ec3d5")


def roof(c, x, y, w, rise, p):
    ink, dark, mid, light, shade, red, glow, gold, trim = p
    peak = x+w//2
    c.poly([(x,y),(peak,y-rise),(x+w,y),(x+w-1,y+1),(x+1,y+1)], red)
    c.poly([(peak,y-rise),(x+w,y),(peak+1,y)], trim)
    c.line(x, y, peak, y-rise, glow)
    c.line(x+1, y+1, x+w-1, y+1, dark)
    for j in range(2, rise, 2):
        c.px(peak-j, y-rise+j, red)
        c.px(peak+j-1, y-rise+j, red)


# ---------------------------------------------------------------------------
# Six architectural languages
# ---------------------------------------------------------------------------

def conventional(c, kind, p):
    ink, dark, wall, lit, shade, red, hot, gold, trim = p

    def tower(x, y, width, bottom, cap=False):
        c.shade_bevel(x, y, width, bottom-y+1, wall, lit, shade)
        for j in range(y+3, bottom, 4):
            c.px(x+1+(j//4)%2, j, shade)
        c.rect(x+width//2, y+2, 1, 3, dark)
        if cap:
            roof(c, x-1, y, width+1, 4, p)
        else:
            c.rect(x-1, y, width+2, 2, shade)
            for i in range(x-1, x+width+1, 3):
                c.rect(i, y-2, 2, 3, wall)
                c.rect(i, y-2, 2, 1, lit)

    if kind == "monolith":
        tower(8, 9, 8, 27, True)
        roof(c, 7, 9, 9, 5, p)
        flag(c, 12, 2, 4, gold)
        tower(3, 17, 5, 27, True)
        tower(16, 17, 5, 27, True)
        flag(c, 4, 9, 5, gold)
        flag(c, 17, 10, 4, gold)
        c.shade_bevel(6, 19, 12, 9, wall, lit, shade)
        for x in (6,10,14,17):
            c.rect(x, 17, 2, 3, wall)
        arch(c, 12, 27, 6, p)
        c.rect(11, 12, 2, 4, "5a8eac")
        c.px(11, 12, WHITE)
        c.rect(3, 28, 18, 1, dark)
    elif kind == "launchpad":
        tower(3, 15, 4, 27)
        c.line(5, 12, 5, 25, dark)
        for y in (12,17,22):
            c.rect(5, y, 8, 1, shade)
            c.line(6, y+3, 10, y, dark)
        c.poly([(13,3),(16,9),(16,23),(10,23),(10,9)], "e4e9e5")
        c.rect(10, 10, 2, 12, WHITE)
        c.rect(15, 10, 2, 13, "99a9b1")
        c.poly([(13,3),(16,9),(10,9)], red)
        c.line(11, 8, 13, 4, hot)
        c.rect(10, 17, 7, 3, red)
        c.disc(13, 13, 2, dark)
        c.disc(13, 13, 1, "66c6e3")
        c.px(12, 12, WHITE)
        for x, s in ((10,-1),(16,1)):
            c.poly([(x,19),(x+3*s,25),(x,24)], red)
        c.rect(11, 24, 5, 2, dark)
        c.rect(3, 26, 18, 3, shade)
        c.rect(2, 26, 20, 1, lit)
        flag(c, 3, 7, 6, gold)
    else:
        harbor, small = kind == "harbor", kind == "house"
        bottom = 17 if harbor else 20
        x, width = (6,12) if small else (4,16)
        if harbor:
            pier(c, p, 19)
            x, width = 3, 12
            c.line(18, 5, 18, 17, dark)
            c.poly([(17,6),(17,14),(12,14)], lit)
            flag(c, 16, 3, 3, gold)
        c.shade_bevel(x, 11, width, bottom-10, wall, lit, shade)
        c.rect(x, bottom-1, width, 2, shade)
        roof(c, x-1, 11, width+1, 6 if not small else 5, p)
        if kind == "hall":
            tower(3, 12, 4, 20)
            tower(17, 12, 4, 20)
            flag(c, 11, 2, 5, gold)
        elif kind == "barracks":
            tower(3, 10, 5, 20)
            tower(16, 10, 5, 20)
            c.line(9, 5, 15, 11, lit)
            c.line(15, 5, 9, 11, lit)
            c.disc(12, 8, 1, gold)
        elif small:
            c.rect(15, 5, 2, 5, dark)
            c.rect(14, 5, 4, 1, shade)
        center = x+width//2
        arch(c, center, bottom, 5, p)
        for xx in (x+2, x+width-3):
            c.rect(xx, 14, 2, 3, dark)
            c.px(xx, 14, gold)
        c.px(x+1, bottom-2, lit)


def mechanical(c, kind, p):
    ink, dark, steel, lit, shade, brass, hot, fire, rim = p

    def plate(x, y, w, h):
        c.shade_bevel(x, y, w, h, steel, lit, dark)
        c.rect(x+1, y+h-2, w-2, 1, shade)
        for xx in range(x+1, x+w-1, 4):
            c.px(xx, y+1, lit)
            c.px(xx, y+h-2, ink)

    def stack(x, y, bottom):
        c.rect(x, y, 3, bottom-y+1, shade)
        c.line(x, y, x, bottom, lit)
        c.rect(x-1, y, 5, 2, dark)
        c.rect(x-1, y, 5, 1, rim)
        c.rect(x, y+3, 3, 1, brass)
        c.px(x+1, y-1, "8a91a0")
        c.rect(x, y-3, 2, 2, "677386")
        c.px(x-1, y-3, "98a0aa")

    def furnace(x, y, w):
        c.rect(x, y, w, 5, ink)
        for xx in range(x+1, x+w-1, 2):
            c.rect(xx, y+1, 1, 3, fire)
            c.px(xx, y+2, hot)
        c.rect(x, y+4, w, 1, brass)

    if kind == "monolith":
        stack(3, 9, 25)
        stack(18, 8, 25)
        plate(7, 5, 10, 22)
        plate(4, 17, 16, 11)
        gear(c, 12, 10, 6, p)
        c.disc(12, 10, 3, ink)
        c.disc(12, 10, 2, fire)
        c.disc(12, 10, 1, hot)
        for x in (6,17):
            c.rect(x, 17, 2, 9, brass)
            c.px(x, 18, hot)
        furnace(8, 20, 9)
        plate(3, 26, 18, 3)
    elif kind == "launchpad":
        plate(3, 9, 5, 18)
        for y in range(10, 26, 4):
            c.line(4, y, 7, y+3, brass)
            c.rect(6, y, 8, 1, rim)
        c.poly([(14,3),(17,8),(18,21),(16,25),(10,25),(9,21),(10,8)], steel)
        c.poly([(14,3),(14,23),(10,23),(10,9)], rim)
        c.poly([(14,3),(17,8),(10,8)], brass)
        c.line(11, 9, 11, 22, lit)
        c.rect(10, 12, 8, 2, fire)
        c.rect(13, 15, 3, 6, dark)
        c.rect(14, 16, 1, 4, hot)
        for x in (8,17):
            plate(x, 17, 3, 9)
            c.rect(x, 22, 3, 2, fire)
        plate(2, 26, 20, 3)
        for x in range(4, 21, 4):
            c.line(x, 27, x+1, 26, hot)
    else:
        small, dock = kind == "house", kind == "harbor"
        bottom = 17 if dock else 20
        if dock:
            pier(c, p, 19)
        stack(5, 7 if small else 5, 14)
        stack(15, 8 if small else 6, 14)
        x, w = (5,14) if small else (3,18)
        plate(x+2, 10, w-4, bottom-9)
        plate(x, 13, w, bottom-12)
        c.rect(x+1, 12, w-2, 2, shade)
        gear(c, 11 if dock else 12, 10, 3 if small else 4, p)
        furnace(x+3, bottom-5, w-6)
        if kind == "barracks":
            for xx in (3,18):
                plate(xx, 9, 3, 11)
                c.rect(xx, 11, 3, 2, fire)
        elif dock:
            c.line(19, 6, 19, 15, lit)
            c.line(13, 6, 20, 6, brass)
            c.line(14, 7, 14, 10, ink)
        elif kind == "hall":
            c.rect(3, 18, 3, 3, brass)
            c.rect(18, 18, 3, 3, brass)


def psionic(c, kind, p):
    ink, dark, ivory, lit, shade, violet, glow, gold, trim = p
    tall = c.h == 32
    base = 26 if tall else 17
    radius = 7 if kind == "house" else 9

    def dais(y, r):
        c.poly([(12-r,y-2),(12+r,y-2),(12+r-3,y+1),(12-r+3,y+1)], shade)
        c.rect(12-r, y-3, 2*r+1, 2, ivory)
        c.rect(12-r, y-3, 2*r+1, 1, lit)
        c.rect(13-r, y-1, 2*r-1, 1, gold)
        c.px(12, y+1, violet)

    def rune(x, y):
        diamond(c, x, y, 1, 2, violet, glow, trim)

    if kind == "monolith":
        dais(26, 9)
        c.rect(9, 19, 7, 4, ivory)
        c.rect(8, 19, 9, 1, gold)
        crystal(c, 12, 2, 18, 5, p)
        crystal(c, 4, 10, 20, 2, p)
        crystal(c, 20, 9, 19, 2, p)
        c.line(8, 21, 5, 19, gold)
        c.line(16, 21, 19, 19, gold)
        rune(5, 5)
        rune(19, 4)
    elif kind == "launchpad":
        dais(26, 9)
        for s in (-1,1):
            x = 12+s*8
            c.poly([(x,22),(x-s*3,22),(x-s,10),(12+s*4,5),
                    (12+s*7,7),(x,12)], ivory)
            c.stroke([(x-s*2,21),(x-s,12),(12+s*5,6)], gold)
            c.line(x, 13, x, 21, shade)
        crystal(c, 12, 5, 20, 3, p)
        c.rect(9, 15, 7, 1, gold)
        diamond(c, 12, 3, 2, 1, gold, lit, shade)
        rune(4, 7)
        rune(20, 7)
    else:
        if kind == "harbor":
            dais(18, 9)
            c.line(3, 19, 7, 19, gold)
            c.line(16, 19, 20, 19, gold)
            base = 18
        else:
            dais(base, radius)
        for x in (12-radius+2, 12+radius-3):
            c.shade_bevel(x, 11, 3, base-13+2, ivory, lit, shade)
            c.rect(x-1, 10, 5, 1, gold)
        c.rect(8, base-5, 9, 3, ivory)
        c.rect(8, base-5, 9, 1, gold)
        if kind == "barracks":
            for x in (6,12,18):
                crystal(c, x, 3 if x == 12 else 5, 12, 2, p)
        elif kind == "house":
            crystal(c, 12, 5, 12, 3, p)
            rune(5, 8)
        elif kind == "harbor":
            crystal(c, 10, 3, 12, 3, p)
            c.stroke([(16,13),(19,9),(18,5)], gold)
            rune(19, 5)
        else:
            crystal(c, 12, 2, 12, 4, p)
            rune(4, 7)
            rune(20, 7)
        c.px(12, base-3, violet)
    c.line(8, c.h-2, 16, c.h-2, SHADOW)


def genetic(c, kind, p):
    ink, deep, shell, lit, rib, green, glow, pink, bone = p

    def sac(x, y, r, hue):
        c.disc(x, y, r, deep)
        c.disc(x, y, max(1,r-1), hue)
        c.px(x-1, y-1, glow if hue == green else "ffd1dc")
        c.px(x, y, hue)

    def tendril(points):
        for dx in (0,1):
            c.stroke([(x+dx,y) for x,y in points], shell if dx else rib)
        c.stroke(points, green)

    def nest(y):
        c.ellipse(12, y, 9, 3, deep)
        c.ellipse(11, y-1, 8, 2, shell)
        for x in (5,9,15,19):
            c.line(x, y+1, x+(1 if x<12 else -1), y-2, bone)
        c.line(8, y, 16, y, green)

    if kind == "monolith":
        nest(26)
        for y in range(3, 25):
            dx = round(5*math.sin((y-3)*math.pi/9))
            if y % 3 == 0:
                c.line(12-abs(dx), y, 12+abs(dx), y, rib)
                c.px(12, y, bone)
            for x, hue in ((12+dx,green),(12-dx,pink)):
                c.rect(x-1, y, 3, 1, shell)
                c.px(x, y, hue)
                if y % 4 == 1:
                    c.px(x-1, y, glow if hue == green else "ffc1e0")
        sac(12, 4, 2, pink)
        for x, s in ((4,1),(19,-1)):
            tendril([(x,25),(x-s,19),(x+s,16),(x,13)])
            sac(x, 13, 2, green)
    elif kind == "launchpad":
        nest(26)
        c.ellipse(12, 15, 5, 10, shell)
        c.poly([(12,3),(16,10),(14,18),(12,23),(9,17),(8,11)], rib)
        c.ellipse(12, 13, 3, 6, deep)
        c.ellipse(12, 12, 2, 5, pink)
        c.line(11, 9, 11, 14, "ffb6d9")
        for s in (-1,1):
            tendril([(12+s*4,25),(12+s*8,21),(12+s*9,14),
                     (12+s*7,10),(12+s*5,12)])
            for y in (12,16,20):
                c.line(12+s*5, y, 12+s*2, y+2, bone)
            sac(12+s*7, 21, 2, green)
    else:
        small, dock = kind == "house", kind == "harbor"
        y, r = (13,7) if small else (12,9)
        if dock:
            pier(c, p, 19)
            y, r = 11, 8
        c.ellipse(12, y+2, r, 6, deep)
        c.ellipse(11, y, r-1, 6, shell)
        c.ellipse(10, y-2, r-3, 4, rib)
        c.stroke([(5,y+4),(6,y),(9,y-4),(12,y-5),(16,y-3),(19,y+3)], bone)
        for s in (-1,1):
            x = 12+s*(r-1)
            tendril([(x, y+5),(x-s*2, y+1),(x-s*3, y-3)])
            sac(x-s*2, y-3, 2, green)
        sac(12, y-4, 3, pink)
        c.ellipse(12, y+4, 3, 3, deep)
        c.line(10, y+3, 12, y+1, green)
        c.px(13, y+3, glow)
        if kind == "hall":
            tendril([(11,8),(8,5),(10,3)])
            sac(10, 4, 2, green)
        elif kind == "barracks":
            for x in (4,8,16,20):
                c.poly([(x-1,12),(x,4),(x+1,10)], bone)
                c.px(x, 5, pink)
        elif dock:
            tendril([(17,15),(20,11),(20,6),(17,4)])
            sac(17, 4, 2, pink)


def digital(c, kind, p):
    ink, deep, navy, lit, face, cyan, white, purple, blue = p

    def voxel(x, y, w, h):
        c.rect(x, y, w, h, navy)
        c.rect(x, y, w, 2, face)
        c.rect(x+w-3, y+2, 3, h-2, deep)
        c.line(x, y, x+w-1, y, cyan)
        c.line(x, y, x, y+h-1, blue)
        c.line(x+w-1, y+1, x+w-1, y+h-1, cyan)
        c.rect(x+1, y+h-1, w-2, 1, face)
        c.px(x, y, white)
        for i in range(x+3, x+w-2, 4):
            c.px(i, y+1, blue)

    def grid(x, y, w, h):
        c.rect(x, y, w, h, navy)
        for i in range(x, x+w, 4):
            c.rect(i, y, 1, h, blue)
        for j in range(y, y+h, 3):
            c.rect(x, j, w, 1, cyan)
        c.px(x, y, white)

    def frame(x, y, side, hue):
        c.stroke([(x,y),(x+side,y),(x+side,y+side),(x,y+side),(x,y)], hue)

    if kind == "monolith":
        voxel(3, 24, 18, 5)
        voxel(6, 21, 12, 4)
        c.rect(10, 12, 5, 9, blue)
        c.rect(11, 12, 2, 10, cyan)
        c.line(11, 14, 11, 20, white)
        frame(8, 3, 11, purple)
        frame(4, 7, 11, cyan)
        for x,y in ((4,7),(15,7),(4,18),(15,18)):
            c.line(x, y, x+4, y-4, cyan)
            c.px(x, y, white)
        frame(8, 9, 5, blue)
        diamond(c, 11, 11, 2, 3, cyan, white, blue)
        c.rect(5, 26, 5, 1, cyan)
        c.rect(14, 26, 5, 1, purple)
    elif kind == "launchpad":
        grid(2, 23, 20, 6)
        voxel(3, 19, 3, 6)
        voxel(18, 19, 3, 6)
        c.poly([(12,3),(20,21),(13,18),(12,22),(10,18),(4,21)], deep)
        c.poly([(12,3),(12,18),(5,20)], face)
        c.stroke([(4,21),(12,3),(20,21)], cyan)
        c.line(12, 5, 12, 17, white)
        c.poly([(12,9),(14,15),(10,15)], purple)
        c.line(7, 20, 11, 18, blue)
        c.line(13, 18, 17, 20, blue)
        diamond(c, 5, 9, 1, 2, cyan, white, blue)
        diamond(c, 19, 7, 1, 2, cyan, white, blue)
    else:
        dock = kind == "harbor"
        y = 17 if dock else 20
        if dock:
            pier(c, p, 19)
            grid(3, 17, 18, 3)
        voxel(3, y-8, 18, 9)
        if kind == "house":
            voxel(6, 8, 12, 8)
            grid(7, 8, 10, 4)
        elif kind == "barracks":
            for x in (4,14):
                voxel(x, 6, 6, 10)
                c.rect(x+2, 8, 2, 4, purple)
            voxel(9, 12, 6, 8)
        elif dock:
            voxel(4, 7, 10, 9)
            c.stroke([(17,16),(17,5),(20,5),(20,8)], cyan)
            c.rect(18, 8, 3, 2, purple)
        else:
            voxel(6, 8, 12, 8)
            voxel(9, 5, 6, 6)
            grid(6, 10, 12, 4)
        c.rect(9, y-4, 6, 5, deep)
        c.stroke([(9,y),(9,y-5),(14,y-5),(14,y)], cyan)
        c.rect(5, y-3, 3, 1, purple)
        c.rect(16, y-3, 3, 1, cyan)
        diamond(c, 12, 4 if kind != "hall" else 3, 2, 2, cyan, white, blue)


def ecological(c, kind, p):
    ink, deep, bark, lit, wood, green, leaf, pink, gold = p

    def trunk(x, top, bottom, radius):
        c.poly([(x-radius,top),(x+radius,top),(x+radius-1,bottom-4),
                (x+radius+3,bottom),(x-radius-3,bottom),(x-radius+1,bottom-5)], bark)
        c.stroke([(x-radius,top),(x-radius+1,bottom-5),(x-radius-2,bottom)], lit)
        c.stroke([(x+1,top),(x+2,bottom-5),(x+radius+2,bottom)], deep)
        c.line(x, top+2, x-1, bottom-3, wood)

    def vine(points):
        c.stroke(points, green)
        for x,y in points[1:-1]:
            c.px(x-1, y, leaf)

    if kind == "monolith":
        trunk(12, 9, 28, 4)
        for s in (-1,1):
            c.stroke([(12,19),(12+s*5,15),(12+s*7,10)], bark)
            c.stroke([(12,18),(12+s*5,14),(12+s*7,9)], lit)
            c.stroke([(12,23),(12+s*3,26),(12+s*9,28)], gold)
        for x,y,rx,ry in ((7,12,5,4),(17,11,5,4),(12,8,7,5),
                           (6,8,4,3),(17,6,4,3),(11,5,5,3)):
            foliage(c, x, y, rx, ry)
        for x,y in ((5,8),(10,4),(15,6),(19,10),(11,12),(7,13)):
            blossom(c, x, y)
        vine([(8,14),(10,17),(9,20),(13,22),(14,25)])
        c.px(12, 18, gold)
        c.px(13, 19, gold)
    elif kind == "launchpad":
        trunk(12, 20, 28, 3)
        for s in (-1,1):
            c.poly([(12+s*2,23),(12+s*9,18),(12+s*9,9),
                    (12+s*5,13),(12+s*3,18)], "218648")
            c.stroke([(12+s*2,23),(12+s*7,17),(12+s*9,9)], leaf)
            c.stroke([(12+s*3,27),(12+s*8,23),(12+s*9,18)], wood)
            c.line(12+s*4, 21, 12+s*8, 18, gold)
        c.poly([(12,3),(16,10),(15,18),(12,23),(9,18),(8,10)], "e8dfb9")
        c.poly([(12,3),(12,22),(9,17),(9,10)], "fff9d9")
        c.stroke([(12,4),(15,11),(14,18),(12,22)], "b79862")
        c.ellipse(12, 12, 2, 4, green)
        c.line(11, 10, 11, 13, leaf)
        blossom(c, 12, 6)
        blossom(c, 5, 21)
        blossom(c, 19, 21)
    else:
        dock, small = kind == "harbor", kind == "house"
        bottom = 17 if dock else 20
        if dock:
            pier(c, p, 19)
        trunk(12, 9, bottom, 5 if not small else 4)
        c.shade_bevel(6, 12, 12, bottom-11, bark, lit, deep)
        c.rect(6, bottom-1, 12, 2, wood)
        arch(c, 12, bottom, 5, p)
        for x in (7,16):
            c.rect(x, 14, 2, 2, gold)
            c.px(x, 15, green)
        clusters = [(7,10,4,3),(16,10,5,3),(11,7,6,4)]
        if small:
            clusters = [(8,10,4,3),(15,10,4,3),(11,8,5,3)]
        if kind == "barracks":
            clusters = [(5,9,3,4),(18,9,3,4),(11,9,5,3)]
            for x in (4,19):
                c.rect(x, 11, 2, 10, bark)
                c.line(x, 11, x, 19, lit)
        if dock:
            clusters = [(6,9,4,3),(13,8,5,4)]
            c.stroke([(17,16),(19,11),(19,6),(16,4)], wood)
            foliage(c, 18, 6, 3, 2)
        for args in clusters:
            foliage(c, *args)
        vine([(6,11),(5,14),(7,16),(6,18)])
        vine([(16,11),(18,13),(17,16)])
        for x,y in ((7,8),(13,6),(16,10)):
            blossom(c, x, y)
        if kind == "hall":
            blossom(c, 11, 3)
            c.px(12, 13, gold)


BUILDERS = (conventional, mechanical, psionic, genetic, digital, ecological)


def make_building(path, kind):
    c = Canvas(24, 32 if kind in KINDS[4:] else 24)
    p = PAL[path]
    BUILDERS[PATHS.index(path)](c, kind, p)
    return finish(c, p[0], 9)


# ---------------------------------------------------------------------------
# Animated units
# ---------------------------------------------------------------------------

UNIT_PATH = {
    "civilian": 0, "settler": 0, "warrior": 0, "mech": 1, "psion": 2,
    "biobeast": 3, "drone": 4, "guardian": 5, "deer": 5, "wolf": 1,
}


def make_unit(name, f):
    c = Canvas(16, 16)
    p = PAL[PATHS[UNIT_PATH[name]]]
    ink, dark, mid, lit, shade, sig, glow, accent, trim = p
    skin, skin_lit = color("cf8755"), color("ffce91")
    if name in ("deer", "wolf", "biobeast"):
        deer, bio = name == "deer", name == "biobeast"
        coat, sun, low = (palette("b77842","efb96e","73442b") if deer else
                          palette("543866","9667a5","362245") if bio else
                          palette("77889c","c2ced3","3d4c62"))
        for x, step in ((4,-1),(6,1),(10,1),(12,-1)):
            c.line(x, 9, x+step*f, 12+(x%3 == 1 and not f), low)
            c.px(x+step*f, 13 if not f else 12, ink)
        c.ellipse(7, 8, 5, 3, coat)
        c.ellipse(6, 7, 4, 2, sun)
        c.rect(4, 9, 7, 2, coat)
        c.poly([(9,8),(10,4+f),(13,4+f),(13,8),(11,9)], coat)
        c.rect(11, 5+f, 3, 3, sun)
        c.rect(12, 7+f, 3, 2, coat)
        c.px(14, 7+f, ink)
        c.px(12, 6+f, ink)
        c.line(10, 5+f, 9, 3+f, sun)
        if deer:
            c.stroke([(11,5+f),(10,3+f),(10,1+f)], low)
            c.line(10, 3+f, 8, 2+f, low)
            c.stroke([(12,4+f),(13,2+f),(13,1+f)], low)
            c.px(5, 7, BONE)
            c.px(7, 8, BONE)
            c.line(3, 7, 2, 5+f, BONE)
        elif bio:
            for x in (4,7,10):
                c.poly([(x-1,7),(x,3+f),(x+1,6)], sig)
                c.px(x, 4+f, glow)
            c.line(3, 8, 1, 5-f, accent)
            c.px(12, 6+f, accent)
            c.line(5, 9, 9, 8, sig)
        else:
            c.poly([(3,9),(1,6+f),(2,4+f),(5,7)], coat)
            c.line(2, 5+f, 4, 7, sun)
            c.poly([(11,5),(12,2+f),(13,5)], low)
            c.line(8, 9, 11, 8, "e5e0ce")
    elif name == "drone":
        y = 7-f
        for s in (-1,1):
            x = 8+s*5
            c.line(8+s*2, y, x, y+1-2*f, shade)
            c.shade_bevel(x-1, y-2+f, 3, 5, mid, sig, dark)
            c.line(x-2, y-2+f, x+1, y-2+f, sig)
            c.px(x, y+3+f, glow)
            c.px(x, y+4+f, sig)
        c.poly([(8,y-4),(12,y),(10,y+3),(6,y+3),(4,y)], mid)
        c.stroke([(4,y),(8,y-4),(12,y)], sig)
        c.rect(5, y, 7, 2, dark)
        c.rect(6, y, 5, 1, sig)
        c.px(8, y, WHITE)
        diamond(c, 8, y+4, 1, 1, accent, glow, sig)
    elif name == "psion":
        y = 4-f
        c.poly([(7,y+3),(10,y+3),(13,12-f),(3,12-f)], mid)
        c.poly([(8,y+4),(10,y+4),(11,11-f),(8,10-f)], sig)
        c.line(4, 11-f, 12, 11-f, accent)
        c.ellipse(8, y+1, 3, 3, sig)
        c.rect(6, y+1, 5, 2, dark)
        c.px(7, y+1, glow)
        c.px(9, y+1, glow)
        c.line(5, y, 8, y-2, glow)
        diamond(c, 3, 6+f*2, 1, 2, sig, glow, trim)
        diamond(c, 13, 8-f*3, 1, 2, sig, glow, trim)
        c.px(8, 13-f, accent)
    else:
        mech = name == "mech"
        guardian = name == "guardian"
        clothes = {
            "civilian": ("397c99","7ac3cc","25465c"),
            "settler": ("ac6336","e3a557","734027"),
            "warrior": ("8f3340","ed6652","573245"),
            "mech": ("58667a","a3b8c9","30394c"),
            "guardian": ("287541","8af05e","13442e"),
        }
        coat, sun, low = palette(*clothes[name])
        for x,s in ((6,-1),(9,1)):
            dx = s*f
            c.rect(x+dx, 10, 2, 3, low)
            c.rect(x+dx-(s < 0), 12+(f and s > 0), 3, 1, dark)
        c.shade_bevel(5, 7, 6, 5, coat, sun, low)
        c.rect(5, 10, 6, 1, dark)
        c.px(8, 10, GOLD)
        c.line(5, 8, 3+f, 10-f, coat)
        c.line(10, 8, 12, 10-2*f, coat)
        c.px(3+f, 10-f, skin_lit)
        c.px(12, 10-2*f, skin_lit)
        c.rect(5, 3, 6, 5, skin)
        c.rect(5, 3, 5, 4, skin_lit)
        c.px(7, 5, ink)
        c.px(10, 5, ink)
        c.px(9, 7, low)
        if name == "civilian":
            c.ellipse(7, 3, 3, 2, "834529")
            c.rect(5, 3, 2, 3, "834529")
            c.line(5, 2, 8, 2, "c47c41")
            c.px(10, 3, "834529")
            c.rect(3+f, 8-f, 2, 2, "e5bc72")
        elif name == "settler":
            c.shade_bevel(2, 6, 4, 6, "915832", "d79956", dark)
            c.rect(2, 7, 4, 1, BONE)
            c.ellipse(8, 3, 5, 1, "d3973d")
            c.rect(6, 1, 5, 3, "efbd5f")
            c.line(4, 3, 12, 3, "ffdc84")
            c.line(13, 5+f, 12, 13, dark)
        elif name == "warrior":
            c.ellipse(8, 4, 4, 3, "8395a8")
            c.rect(4, 4, 8, 2, "c2d0d8")
            c.rect(6, 5, 5, 1, ink)
            c.line(7, 2, 10, 1, sig)
            c.line(12, 10-f, 13-f*3, 3+f, "d9e6eb")
            c.rect(11, 8-f, 3, 1, GOLD)
            c.ellipse(4, 9+f, 2, 3, sig)
            c.line(4, 7+f, 4, 11+f, GOLD)
            c.line(3, 9+f, 5, 9+f, GOLD)
        elif mech:
            c.shade_bevel(4, 2, 8, 6, mid, lit, dark)
            c.rect(5, 4, 6, 2, ink)
            c.rect(6, 4, 4, 1, accent)
            for x in (2,11):
                c.shade_bevel(x, 6+f, 3, 5, mid, lit, dark)
                c.rect(x, 7+f, 3, 1, sig)
            c.rect(7, 8, 3, 2, accent)
            c.px(8, 8, glow)
            c.rect(5, 12, 3, 2-f, mid)
            c.rect(9, 12, 3, 1+f, mid)
        elif guardian:
            foliage(c, 7, 4, 4, 3)
            c.rect(6, 5, 5, 2, dark)
            c.px(7, 5, glow)
            c.px(10, 5, glow)
            c.line(12, 4-f, 12, 13, lit)
            c.line(12, 5-f, 14, 3-f, sig)
            blossom(c, 12, 3+f)
            foliage(c, 4, 8+f, 2, 2)
    return finish(c, ink, 5)


# ---------------------------------------------------------------------------
# Ships and coastal silhouettes
# ---------------------------------------------------------------------------

def make_ship(path):
    c = Canvas(20, 16)
    p = PAL[path]
    ink, dark, mid, lit, shade, sig, glow, accent, trim = p
    if path == "conventional":
        c.poly([(2,9),(17,9),(16,12),(13,13),(5,13)], "75432a")
        c.line(2, 9, 17, 9, "e6ac60")
        c.line(5, 11, 15, 11, "b67638")
        c.line(9, 2, 9, 10, dark)
        c.poly([(8,3),(8,8),(3,8),(5,6)], mid)
        c.poly([(10,3),(15,8),(10,8)], lit)
        c.line(5, 7, 8, 7, sig)
        flag(c, 9, 1, 3, accent)
        for x in (6,10,14):
            c.px(x, 11, GOLD)
    elif path == "mechanical":
        c.poly([(2,8),(17,8),(15,12),(5,13)], dark)
        c.rect(3, 8, 14, 3, mid)
        c.rect(4, 8, 12, 1, lit)
        c.shade_bevel(6, 5, 8, 4, mid, lit, dark)
        for x in (6,11):
            c.rect(x, 2, 3, 5, shade)
            c.rect(x, 2, 3, 1, sig)
            c.px(x, 1, "8895a0")
        c.line(13, 7, 17, 6, lit)
        c.rect(5, 10, 10, 1, accent)
        for x in (6,9,12):
            c.px(x, 10, glow)
    elif path == "psionic":
        c.poly([(2,8),(9,11),(17,8),(14,12),(6,12)], mid)
        c.stroke([(2,8),(9,11),(17,8)], accent)
        crystal(c, 10, 1, 9, 3, p)
        for x in (4,16):
            diamond(c, x, 5, 1, 2, sig, glow, trim)
        c.line(6, 13, 13, 13, trim)
        c.px(10, 13, glow)
    elif path == "genetic":
        c.ellipse(9, 9, 7, 4, mid)
        c.poly([(4,8),(1,4),(2,10),(1,12),(6,11)], shade)
        c.poly([(13,9),(17,5),(17,10),(14,12)], sig)
        c.ellipse(9, 7, 4, 3, shade)
        for x in (5,8,11,14):
            c.stroke([(x-1,6),(x+1,8),(x,11)], trim)
        c.disc(9, 6, 2, accent)
        c.px(8, 5, "ffc4de")
        c.px(15, 8, glow)
        c.line(6, 11, 12, 12, sig)
    elif path == "digital":
        c.poly([(2,9),(7,5),(16,6),(18,8),(12,12),(4,12)], mid)
        c.poly([(5,8),(10,3),(14,8)], shade)
        c.stroke([(2,9),(7,5),(16,6),(18,8),(12,12),(4,12)], sig)
        c.line(5, 9, 15, 9, accent)
        c.line(7, 11, 13, 11, sig)
        c.px(17, 8, glow)
        diamond(c, 10, 4, 2, 2, sig, glow, trim)
        c.line(4, 13, 8, 13, trim)
        c.line(11, 13, 14, 13, trim)
    else:
        c.poly([(2,8),(7,10),(15,9),(17,6),(16,11),(12,13),(5,12)], "efe2b7")
        c.stroke([(3,9),(7,11),(13,11),(16,9)], lit)
        c.stroke([(15,10),(17,7),(16,4),(17,3)], BONE)
        c.px(18, 4, GOLD)
        c.poly([(9,2),(9,9),(3,8),(5,4)], sig)
        c.poly([(10,2),(15,7),(10,9)], "268641")
        c.line(4, 7, 9, 2, glow)
        c.line(9, 2, 9, 10, lit)
        blossom(c, 8, 5)
        c.px(13, 10, trim)
    return finish(c, ink, 7)


# ---------------------------------------------------------------------------
# Natural props
# ---------------------------------------------------------------------------

def make_prop(name):
    c = Canvas(16, 16)
    ink = OAK_INK if name.startswith("tree") or name == "farmland" else STONE_INK
    if name.startswith("tree"):
        c.shade_bevel(6, 7, 4, 7, "81502d", "bd8850", "553623")
        c.line(6, 12, 4, 13, "81502d")
        c.line(9, 12, 11, 13, "553623")
        if name in ("tree_oak","tree_eco"):
            eco = name == "tree_eco"
            scheme = None if eco else palette("215936","3c8237","6ca63f","a6cf57")
            for x,y,rx,ry in ((5,8,4,3),(10,8,4,3),(8,4,5,3),(5,5,3,2)):
                foliage(c, x, y, rx, ry, scheme)
            if eco:
                for x,y in ((4,6),(9,3),(11,8)):
                    blossom(c, x, y)
                c.px(7, 11, GOLD)
        elif name == "tree_palm":
            c.stroke([(7,13),(9,9),(8,5),(7,4)], "be874c")
            for x,y in ((1,5),(3,9),(5,2),(11,2),(14,5),(13,9)):
                c.line(8, 5, x, y, "21854f")
                c.line(7, 4, x, max(1,y-1), "7bd758")
            c.disc(7, 6, 1, "93512b")
            c.disc(10, 6, 1, "b16c38")
        else:
            snow = name == "tree_snow"
            for top, bottom, rx in ((5,12,6),(3,9,5),(1,6,3)):
                c.poly([(8,top),(8+rx,bottom),(8-rx,bottom)], "195742")
                c.poly([(8,top),(8,bottom-1),(8-rx,bottom)], "348653")
                c.line(8-rx, bottom, 8, top, "77b459")
                if snow:
                    c.poly([(8,top),(8+rx-1,bottom-2),(8,bottom-3),
                            (9-rx,bottom-2)], "d1e4ed")
                    c.line(8, top, 9-rx, bottom-2, WHITE)
    elif name == "volcano":
        c.poly([(1,13),(5,6),(6,4),(10,4),(14,13)], "574253")
        c.poly([(1,13),(6,4),(8,5),(6,12)], "927266")
        c.ellipse(8, 5, 3, 1, "302839")
        c.line(6, 5, 10, 5, "ff7831")
        c.stroke([(8,5),(9,7),(8,9),(11,12)], "ef4929")
        c.stroke([(7,5),(6,8),(4,10)], "ffbd43")
        c.disc(7, 2, 1, "a28d8e")
        c.px(10, 2, "f5a34c")
        c.rect(2, 13, 12, 1, "3c3444")
    elif name.startswith("ore_"):
        colors = {
            "ore_stone": ("737f8b","bdcbd1","424b61"),
            "ore_iron": ("a26247","eeaa75","653e3e"),
            "ore_gold": ("d89127","ffed83","80551b"),
            "ore_crystal": ("834bdd","efb7ff","4a2d91"),
        }
        body, light, deep = palette(*colors[name])
        c.ellipse(8, 11, 6, 3, "49576a")
        c.poly([(2,11),(4,6),(8,5),(11,10),(8,13)], "7f8997")
        c.line(4, 6, 8, 5, "bdc8cd")
        if name == "ore_crystal":
            for x,y,r in ((4,5,2),(8,2,3),(12,6,2)):
                diamond(c, x, (y+12)//2, r, (12-y)//2, body, light, deep)
        else:
            for x,y,r in ((5,8,2),(9,6,3),(11,10,2)):
                c.poly([(x-r,y+1),(x-1,y-r),(x+1,y-r),
                        (x+r,y),(x+1,y+2),(x-r+1,y+2)], body)
                c.line(x-r, y+1, x-1, y-r, light)
                c.line(x+1, y+2, x+r, y, deep)
                c.px(x, y-1, light)
    elif name == "ruins":
        c.shade_bevel(2, 11, 12, 3, "858778", "c2bea0", "555f57")
        for x,y in ((3,4),(10,7)):
            c.shade_bevel(x, y, 3, 12-y, "a59c86", "ded2ac", "655f55")
            c.rect(x-1, y, 5, 2, "beb598")
            c.rect(x-1, y, 5, 1, "e5dbb5")
        c.poly([(3,4),(5,2),(10,2),(9,4)], "a59c86")
        c.stroke([(4,4),(5,6),(4,8),(6,10)], "498342")
        c.px(11, 7, "8cba56")
        c.rect(7, 10, 2, 2, "aeaa91")
    else:
        c.shade_bevel(1, 3, 14, 11, "92582f", "deaa5d", "593e29")
        for y in (5,8,11):
            c.line(2, y+1, 13, y+1, "643d28")
            for x in (3,6,9,12):
                c.line(x, y, x-1, y-2, "739c38")
                c.line(x, y, x+1, y-2, "e1c149")
                c.px(x, y-1, "ffee83")
        c.line(2, 12, 13, 12, "d39645")
    return finish(c, ink, 5)


# ---------------------------------------------------------------------------
# Asset inventory, sprite sheets and editable Aseprite containers
# ---------------------------------------------------------------------------

ART = {}
RECORDS = {}


def register(group, name, canvas, ink, **metadata):
    rel = f"sprites/{group}/{name}.png"
    canvas.save(OUT / rel)
    ART[name] = canvas
    RECORDS[name] = {
        "file": rel, "group": group, "width": canvas.w, "height": canvas.h,
        "anchor": [canvas.w//2, canvas.h-2],
        "outline": "#" + bytes(color(ink)[:3]).hex(), **metadata,
    }


def generate_sprites():
    for path in PATHS:
        for kind in KINDS:
            register("buildings", f"{path}_{kind}", make_building(path, kind),
                     PAL[path][0], path=path, kind=kind)
    for name in UNITS:
        strip = Canvas(32, 16)
        for f in range(2):
            frame = make_unit(name, f)
            register("units", f"{name}_f{f}", frame,
                     PAL[PATHS[UNIT_PATH[name]]][0], unit=name, frame=f)
            strip.blit(frame, f*16, 0)
        strip.save(SPRITES / "units" / f"{name}_strip.png")
    for path in PATHS:
        register("ships", "ship_"+path, make_ship(path), PAL[path][0], path=path)
    for name in PROPS:
        ink = OAK_INK if name.startswith("tree") or name == "farmland" else STONE_INK
        register("nature", name, make_prop(name), ink, prop=name)


def pack_sheet(filename, cols, rows, cw, ch, names):
    sheet = Canvas(cols*cw, rows*ch)
    placements = []
    for i, name in enumerate(names):
        art = ART[name]
        x = (i % cols)*cw + (cw-art.w)//2
        y = (i // cols)*ch + ch-art.h
        sheet.blit(art, x, y)
        rect = [x,y,art.w,art.h]
        RECORDS[name]["sheet"] = filename
        RECORDS[name]["rect"] = rect
        placements.append((name, x, y, art))
    sheet.save(SHEETS / filename)
    return sheet, placements, {
        "file": f"sheets/{filename}", "size": [sheet.w,sheet.h],
        "grid": [cols,rows], "cell": [cw,ch], "alignment": "bottom-center",
        "assets": list(names),
    }


def ase_string(text):
    data = text.encode("utf-8")
    return struct.pack("<H", len(data)) + data


def ase_chunk(kind, body):
    return struct.pack("<IH", len(body)+6, kind) + body


def write_aseprite(path, w, h, layers, duration=220):
    # Each layer holds one independently editable asset.
    # Frame entries are (x, y, Canvas) with full RGBA compressed cels.
    frame_count = len(layers[0][1])
    if any(len(frames) != frame_count for _, frames in layers):
        raise ValueError("Every Aseprite layer needs the same frame count")
    frames_out = []
    for fi in range(frame_count):
        chunks = []
        if fi == 0:
            for name, _ in layers:
                layer = struct.pack("<HHHHHHB3x", 1, 0, 0, 0, 0, 0, 255)
                chunks.append(ase_chunk(0x2004, layer + ase_string(name)))
        for index, (_, frames) in enumerate(layers):
            x, y, art = frames[fi]
            cel = struct.pack("<HhhBHh5xHH", index, x, y, 255, 2, 0, art.w, art.h)
            chunks.append(ase_chunk(0x2005, cel + zlib.compress(art.raw(), 9)))
        payload = b"".join(chunks)
        frames_out.append(struct.pack("<IHHH2xI", len(payload)+16, 0xf1fa,
                                      len(chunks), duration, len(chunks)) + payload)
    body = b"".join(frames_out)
    header = bytearray(128)
    struct.pack_into("<IHHHHHIH", header, 0, len(body)+128, 0xa5e0,
                     frame_count, w, h, 32, 1, duration)
    struct.pack_into("<HBBhhHH", header, 32, 0, 1, 1, 0, 0, 1, 1)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(bytes(header) + body)


def write_json(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n",
                    encoding="utf-8")


def generate_sheets():
    buildings = [f"{path}_{kind}" for path in PATHS for kind in KINDS]
    units = [f"{name}_f{f}" for name in UNITS for f in range(2)]
    misc = ["ship_"+path for path in PATHS] + list(PROPS)
    b, bp, bm = pack_sheet("buildings_sheet.png", 6, 6, 24, 32, buildings)
    u, up, um = pack_sheet("units_sheet.png", 2, 10, 16, 16, units)
    m, mp, mm = pack_sheet("ships_nature_sheet.png", 6, 3, 20, 16, misc)
    write_aseprite(ASE / "buildings_6paths.aseprite", b.w, b.h,
                   [(n, [(x,y,a)]) for n,x,y,a in bp])
    write_aseprite(ASE / "ships_and_nature.aseprite", m.w, m.h,
                   [(n, [(x,y,a)]) for n,x,y,a in mp])
    animated = [(n, [(i*16,0,ART[f"{n}_f{f}"]) for f in range(2)])
                for i,n in enumerate(UNITS)]
    write_aseprite(ASE / "units_animated.aseprite", 160, 16, animated)
    manifest = {
        "format_version": 1, "seed": SEED, "color_mode": "RGBA8",
        "sampling": "nearest", "coordinate_origin": "top-left",
        "rect_format": ["x","y","width","height"],
        "paths": list(PATHS), "building_kinds": list(KINDS),
        "sheets": [bm,um,mm], "sprites": RECORDS,
        "animations": {
            n: {"frames": [f"{n}_f0",f"{n}_f1"], "duration_ms": [220,220],
                "strip": f"sprites/units/{n}_strip.png", "loop": True}
            for n in UNITS
        },
        "aseprite": [
            "aseprite/buildings_6paths.aseprite",
            "aseprite/units_animated.aseprite",
            "aseprite/ships_and_nature.aseprite",
        ],
    }
    write_json(SHEETS / "manifest.json", manifest)


# ---------------------------------------------------------------------------
# Review boards
# ---------------------------------------------------------------------------

BG, PANEL, EDGE, TEXT, MUTED = palette("101c2b","192b3b","355063","f6f0d9","91aec0")
GRASS = palette("8fbe5b","9ac961","7cac4e","b0d46b","6a9c46")
WATER = palette("259db3","31b5c3","1b8fa8","70d7d6","b5efdf")
SAND = palette("dfbd75","efcf88","cfa362","fae3a1","ae8651")
SNOW = palette("a4c8d5","b7d8df","8ab4c9","e6f4ee","789fae")
ROCK = palette("878776","a4a18c","717669","b5ae91","646959")


def tile(w, h, biome="grass", seed=0):
    colors = {"grass": GRASS,"water": WATER,"sand": SAND,
              "snow": SNOW,"rock": ROCK}[biome]
    c = Canvas(w,h,colors[0])
    rng = random.Random(seed + 941)
    for _ in range(w*h//18):
        x, y = rng.randrange(w), rng.randrange(h)
        hue = colors[rng.choice((1,1,2,3))]
        if biome == "water":
            c.rect(x, y, rng.randint(2,5), 1, hue)
            if rng.randrange(4) == 0:
                c.rect(x+2, y+1, 2, 1, colors[1])
        else:
            c.rect(x, y, rng.randint(1,3), 1, hue)
            if biome == "grass" and rng.randrange(3) == 0:
                c.px(x+1, y-1, hue)
    return c


def tile_sprite(sprite, w, h, biome, seed, zoom):
    t = tile(w,h,biome,seed)
    t.blit(sprite, (w-sprite.w)//2, h-sprite.h-1)
    return t.scale_nn(zoom)


def heading(c, title, subtitle):
    c.rect(0, 0, c.w, 55, PANEL)
    c.rect(0, 54, c.w, 1, EDGE)
    c.rect(20, 15, 5, 25, GOLD)
    c.draw_text_5x7(36, 13, title, TEXT, 3)
    c.draw_text_5x7(37, 40, subtitle, MUTED)


def board_buildings():
    c = Canvas(1120, 1000, BG)
    heading(c, "SIX PATHS / ARCHITECTURE",
            "36 BUILDINGS   /   4X INSPECTION   +   1X MAP SCALE   /   RGBA PIXEL ART")
    start, step, top, rowh = 174, 118, 90, 148
    c.draw_text_5x7(20, 69, "ASCENSION", MUTED, 2)
    for j, kind in enumerate(KINDS):
        centered(c, start+j*step+55, 69, kind, TEXT, 2)
    centered(c, 994, 69, "1X SCALE", GOLD, 2)
    for i, path in enumerate(PATHS):
        y = top+i*rowh
        c.rect(12, y, 1096, 143, PANEL)
        c.rect(12, y, 5, 143, SWATCH[i])
        c.draw_text_5x7(28, y+24, f"0{i+1}", SWATCH[i], 3)
        c.draw_text_5x7(28, y+57, path, TEXT, 2)
        for k, idx in enumerate((0,2,4,5,6,7)):
            c.rect(28+k*21, y+87, 18, 15, PAL[path][idx])
        c.draw_text_5x7(28, y+116, "24 PX / 32 PX", MUTED)
        strip = tile(176, 44, "grass", 200+i)
        for j, kind in enumerate(KINDS):
            art = ART[f"{path}_{kind}"]
            x = start+j*step
            c.rect(x-1, y+2, 114, 138, EDGE)
            c.blit(tile_sprite(art,28,34,"grass",i*6+j,4), x, y+3)
            strip.blit(art, 3+j*29, 39-art.h)
        c.rect(892, y+37, 180, 48, EDGE)
        c.blit(strip, 894, y+39)
        centered(c, 982, y+100, "H  H  B  P  M  L", MUTED)
        centered(c, 982, y+115, "NATIVE PIXELS", SWATCH[i])
    c.save(REVIEW / "01_buildings_6paths_comparison.png")


def board_units():
    c = Canvas(1160, 866, BG)
    heading(c, "LIFE / FLEETS / LAND",
            "10 ANIMATED UNITS   /   6 COASTAL SHIPS   /   12 MAP PROPS   /   5X NEAREST")
    sections = ((70,"01  UNITS / IDLE + ACTION"),
                (372,"02  SHIPS / ASCENSION FLEETS"),
                (542,"03  NATURE / MAP PROPS"))
    for y, label in sections:
        c.draw_text_5x7(24,y,label,TEXT,2)
        c.rect(24,y+20,1112,1,EDGE)
    for i, name in enumerate(UNITS):
        x, y = 24+(i%5)*224, 101+(i//5)*130
        c.rect(x,y,210,123,PANEL)
        for f in range(2):
            sprite = ART[f"{name}_f{f}"]
            c.blit(tile_sprite(sprite,19,18,"grass",i,5), x+7+101*f,y+6)
            c.rect(x+8+101*f, y+7, 14, 11, BG)
            c.draw_text_5x7(x+12+101*f,y+9,str(f),TEXT)
        centered(c,x+105,y+102,name,TEXT,2)
    for i,path in enumerate(PATHS):
        x, y = 24+i*186, 403
        c.rect(x,y,174,125,PANEL)
        c.rect(x,y,174,3,SWATCH[i])
        c.blit(tile_sprite(ART["ship_"+path],30,19,"water",i,5),x+12,y+7)
        centered(c,x+87,y+106,path,SWATCH[i],2)
    for i,name in enumerate(PROPS):
        x, y = 24+(i%6)*186, 574+(i//6)*136
        biome = ("snow" if name == "tree_snow" else "sand" if name == "tree_palm"
                 else "rock" if name.startswith("ore") or name == "volcano" else "grass")
        c.rect(x,y,174,128,PANEL)
        c.blit(tile_sprite(ART[name],30,19,biome,30+i,5),x+12,y+6)
        centered(c,x+87,y+107,name.replace("_"," "),TEXT,2)
    c.save(REVIEW / "02_units_and_ships_comparison.png")


# ---------------------------------------------------------------------------
# Living coastline. Everything is drawn at native 480 x 270 first.
# ---------------------------------------------------------------------------

def shore(x):
    return round(194 + 5*math.sin(x/19) + 3*math.sin(x/8)
                 + 2*math.sin(x/37) + 2*math.sin(x/4.8))


def world_ground(c, rng):
    sea = palette("176788","157c99","198ea7","20a6b6","43bec3","78d7ce")
    for x in range(c.w):
        coast = shore(x)
        for y in range(c.h):
            d = y-coast
            wave = math.sin(x*.12+y*.22)+math.sin(x*.046-y*.3)
            patch = math.sin(x*.09+y*.05)+math.sin(y*.15-x*.04)
            if d >= 0:
                band = d + round(wave*2)
                idx = 5 if band<4 else 4 if band<10 else 3 if band<20 else (
                    2 if band<35 else 1 if band<51 else 0)
                hue = sea[idx]
                if d == 0 or (d == 1 and x%5 < 3):
                    hue = color("e3f6db")
                elif d == 3 and x%13 < 6:
                    hue = color("a5e7d5")
            elif d > -8-round(2*math.sin(x*.13)):
                hue = SAND[3 if d > -3 else 1 if d > -6 else 0]
            elif d > -11-round(2*math.sin(x*.13)):
                hue = SAND[2]
            else:
                hue = GRASS[1 if patch > 1.2 else 2 if patch < -1.1 else 0]
                if y < 21+round(5*math.sin(x/26)):
                    hue = color("72a34b")
            c.px(x,y,hue)
    for _ in range(2050):
        x,y = rng.randrange(480),rng.randrange(270)
        d = y-shore(x)
        if d > 6:
            if rng.randrange(3):
                hue = rng.choice(("44b8c2","64cbd0","269eaf","88dbd0"))
                c.rect(x,y,rng.randint(2,6),1,hue)
                if rng.randrange(5) == 0:
                    c.rect(x+2,y+1,2,1,hue)
        elif d < -12:
            hue = rng.choice(("79a94c","b1d46c","689b49","a5cd60"))
            c.rect(x,y,rng.randint(1,3),1,hue)
            if rng.randrange(5) == 0:
                c.px(x+1,y-1,hue)
        elif -7 < d < -2:
            c.px(x,y,rng.choice(SAND))


def road(c, points):
    for radius, hue in ((2,"aa9553"),(1,"d2b86a")):
        for (x0,y0),(x1,y1) in zip(points,points[1:]):
            length = max(abs(x1-x0),abs(y1-y0),1)
            for i in range(length+1):
                x = round(x0+(x1-x0)*i/length)
                y = round(y0+(y1-y0)*i/length)
                c.disc(x,y,radius,hue)


def diorama():
    rng = random.Random(SEED)
    c = Canvas(480,270)
    world_ground(c,rng)
    places = []

    def plant(name,x,bottom):
        art = ART[name]
        places.append((bottom,x-art.w//2,bottom-art.h+1,art))

    # A forested upland with an irregular silhouette.
    for row in range(3):
        for x in range(-5,491,10):
            xx = x+rng.randint(-3,3)
            y = 12+row*10+round(math.sin(x/18)*4)+rng.randint(-2,3)
            name = rng.choice(("tree_pine","tree_oak","tree_oak","tree_pine"))
            if 145 < xx < 210 and row == 0:
                name = "tree_snow"
            if xx > 406 and rng.randrange(3) == 0:
                name = "tree_eco"
            plant(name,xx,y)

    for i,path in enumerate(PATHS):
        left, center = i*80, i*80+40
        coast = shore(center)
        hue = SWATCH[i]
        boundary = blend(hue,"2b4936",.26)
        # The northern border follows the forest and the southern one the tide.
        for x in range(left+2,left+78):
            y = 39+round(2*math.sin(x/7))
            if (x+i)%8 < 6:
                c.px(x,y,boundary)
                c.px(x,y+1,hue)
                c.px(x,shore(x)-13,hue)
        for local in (2,77):
            for y in range(40,shore(left+local)-12):
                x = left+local+round(math.sin(y/9))
                if y%7 < 5:
                    c.px(x,y,boundary)
                    if y%7 < 3:
                        c.px(x+1,y,hue)
        road(c,[(center,65),(center-2,95),(center+2,123),
                (center-2,149),(center,coast-12)])
        road(c,[(left+15,91),(center,94),(left+65,89)])
        road(c,[(left+13,130),(center+1,126),(left+66,130)])
        road(c,[(left+17,157),(center-1,151),(left+65,158)])
        road(c,[(left+18,64),(center,67),(left+60,61)])

        # Landmarks stand against open grass for immediate silhouette recognition.
        plant(f"{path}_monolith",left+21,73+rng.randint(-2,2))
        plant(f"{path}_launchpad",left+59,72+rng.randint(-2,2))
        plant(f"{path}_hall",center,103)
        plant(f"{path}_house",left+15,113+rng.randint(-2,2))
        plant(f"{path}_house",left+65,112+rng.randint(-2,2))
        plant(f"{path}_barracks",left+61,145)
        plant(f"{path}_house",left+19,149)
        plant("farmland",left+14,169)
        plant("farmland",left+30,169)
        plant(f"{path}_harbor",center,coast+2)
        plant("ship_"+path,center+9,coast+28)
        specialist = ("warrior","mech","psion","biobeast","drone","guardian")[i]
        plant(specialist+"_f0",center-7,120)
        plant(specialist+"_f1",left+55,163)
        plant("civilian_f"+str(i%2),center+8,140)
        plant("settler_f"+str((i+1)%2),left+26,95)
        for xx,yy in ((8,82),(71,82),(9,132),(71,169)):
            plant("tree_eco" if i == 5 else rng.choice(("tree_oak","tree_pine")),
                  left+xx,yy+rng.randint(-2,2))
        plant(("ore_stone","ore_iron","ore_crystal","ruins","ore_gold","tree_eco")[i],
              left+42,53)
        if i in (0,3,5):
            plant("tree_palm",left+65,shore(left+65)-5)
        if i in (0,2,5):
            plant("deer_f"+str(i%2),left+40,34)
        if i in (1,4):
            plant("wolf_f"+str(i%2),left+34,33)

    for bottom,x,y,art in sorted(places,key=lambda item:item[0]):
        c.blit(art,x,y)

    # Two small offshore sandbars and a scattering of seabirds.
    for x,y,rx in ((47,249,19),(333,246,24)):
        c.ellipse(x,y,rx+3,7,"55c7c4")
        c.ellipse(x,y,rx+1,5,"b6e6cd")
        c.ellipse(x,y,rx,4,SAND[1])
        c.ellipse(x-2,y-1,rx-4,3,GRASS[2])
        c.blit(ART["tree_palm"],x-8,y-13)
        c.blit(ART["ore_stone"],x+4,y-10)
    for x,y in ((99,237),(107,233),(165,251),(279,226),(286,230),(431,244)):
        c.stroke([(x-2,y-1),(x,y),(x+2,y-1)],"e1f4dc")
    c.scale_nn(2).save(REVIEW / "03_worldbox_diorama_mockup.png")


# ---------------------------------------------------------------------------
# Automated QA. Re-read actual encoded files, compare bytes, inspect silhouettes.
# ---------------------------------------------------------------------------

def rgb_distance(a,b):
    return math.sqrt(sum((a[i]-b[i])**2 for i in range(3)))


def mean_rgb(pixels):
    if not pixels:
        raise ValueError("Empty color sample")
    return [sum(p[k] for p in pixels)/len(pixels) for k in range(3)]


def expected_inventory():
    result = {}
    for path in PATHS:
        for kind in KINDS:
            result[f"{path}_{kind}"] = (24,32 if kind in KINDS[4:] else 24)
        result["ship_"+path] = (20,16)
    for name in UNITS:
        for f in range(2):
            result[f"{name}_f{f}"] = (16,16)
    for name in PROPS:
        result[name] = (16,16)
    return result


def validate():
    expected = expected_inventory()
    errors, checks, decoded = [], {}, {}
    if len(expected) != 74 or set(expected) != set(RECORDS):
        errors.append("Inventory must contain exactly the 74 requested sprites")

    for name, dims in expected.items():
        record = RECORDS.get(name)
        if not record:
            errors.append(f"Missing inventory record: {name}")
            continue
        file = OUT / record["file"]
        if not file.is_file():
            errors.append(f"Missing PNG: {name}")
            continue
        try:
            w,h,raw = read_generated_png(file)
        except (ValueError, OSError, zlib.error, struct.error) as exc:
            errors.append(f"{name}: {exc}")
            continue
        pixels = list(struct.iter_unpack("4B", raw))
        decoded[name] = pixels
        ink = color(record["outline"])
        opaque = {(i%w,i//w) for i,p in enumerate(pixels) if p[3] == 255}
        ratio = len(opaque)/(w*h)
        edge = {(x,y) for x,y in opaque
                if any((x+dx,y+dy) not in opaque
                       for dx,dy in ((1,0),(-1,0),(0,1),(0,-1)))}
        ink_count = sum(p == ink for p in pixels)
        edge_ink = sum(pixels[y*w+x] == ink for x,y in edge)
        coverage = edge_ink/max(1,len(edge))
        if opaque:
            xs,ys = zip(*opaque)
            margins = [min(xs),min(ys),w-1-max(xs),h-1-max(ys)]
        else:
            margins = [w,h,w,h]
        checks[name] = {
            "file": record["file"], "dimensions": [w,h],
            "expected_dimensions": list(dims), "opaque_pixels": len(opaque),
            "opaque_ratio": round(ratio,5), "ink_pixels": ink_count,
            "boundary_pixels": len(edge), "outline_coverage": round(coverage,5),
            "opaque_margins_ltrb": margins,
            "transparent_pixels": sum(p[3] == 0 for p in pixels),
            "shadow_pixels": sum(0 < p[3] < 255 for p in pixels),
            "lossless_roundtrip": raw == ART[name].raw(),
        }
        if (w,h) != dims:
            errors.append(f"{name}: wrong dimensions")
        if not .15 <= ratio <= .90:
            errors.append(f"{name}: opaque ratio {ratio:.3f} outside 0.15..0.90")
        if ink_count < 4 or coverage < .65:
            errors.append(f"{name}: inadequate tinted outline coverage {coverage:.3f}")
        if raw != ART[name].raw():
            errors.append(f"{name}: PNG round-trip mismatch")
        if not any(p[3] == 0 for p in pixels):
            errors.append(f"{name}: missing transparent background")

    motion = {}
    for name in UNITS:
        a,b = ART[name+"_f0"],ART[name+"_f1"]
        delta = sum(x != y for x,y in zip(a.data,b.data))
        strip = Canvas(32,16).blit(a,0,0).blit(b,16,0)
        sw,sh,raw = read_generated_png(SPRITES / "units" / f"{name}_strip.png")
        valid_strip = (sw,sh) == (32,16) and raw == strip.raw()
        motion[name] = {"changed_pixels": delta, "strip_valid": valid_strip}
        if delta < 4 or not valid_strip:
            errors.append(f"{name}: animation or strip validation failed")

    # Compare corresponding, jointly visible material pixels.
    # Equal weighting per building prevents a large landmark dominating a path.
    # Ink is excluded because the six deliberately dark outlines are similar.
    pairs, path_means = [], {}
    minimum_distance = 50.0
    for path in PATHS:
        samples = [p for k in KINDS for p in decoded.get(f"{path}_{k}",[])
                   if p[3] == 255 and p != PAL[path][0]]
        if samples:
            path_means[path] = [round(v,2) for v in mean_rgb(samples)]
    for i,a in enumerate(PATHS):
        for b in PATHS[i+1:]:
            scores, counts = {}, {}
            for kind in KINDS:
                aa = decoded.get(f"{a}_{kind}",[])
                bb = decoded.get(f"{b}_{kind}",[])
                distances = [rgb_distance(x,y) for x,y in zip(aa,bb)
                             if x[3] == y[3] == 255
                             and x != PAL[a][0] and y != PAL[b][0]]
                counts[kind] = len(distances)
                scores[kind] = sum(distances)/len(distances) if distances else 0
            avg = sum(scores.values())/len(KINDS)
            mean_delta = (rgb_distance(path_means[a],path_means[b])
                          if a in path_means and b in path_means else 0)
            passed = avg >= minimum_distance and min(counts.values()) >= 4
            pairs.append({
                "paths": [a,b], "average_rgb_distance": round(avg,3),
                "pooled_mean_rgb_distance": round(mean_delta,3),
                "per_kind_distance": {k:round(v,3) for k,v in scores.items()},
                "joint_material_pixels": counts, "passed": passed,
            })
            if not passed:
                errors.append(f"{a} / {b}: insufficient RGB separation ({avg:.2f})")

    auxiliary = {}
    for rel, dims in {
        "sheets/buildings_sheet.png": (144,192),
        "sheets/units_sheet.png": (32,160),
        "sheets/ships_nature_sheet.png": (120,48),
        "review/01_buildings_6paths_comparison.png": (1120,1000),
        "review/02_units_and_ships_comparison.png": (1160,866),
        "review/03_worldbox_diorama_mockup.png": (960,540),
    }.items():
        try:
            w,h,raw = read_generated_png(OUT / rel)
            auxiliary[rel] = {"size": [w,h], "passed": (w,h) == dims}
            if (w,h) != dims:
                errors.append(f"Auxiliary dimensions incorrect: {rel}")
        except (OSError, ValueError, zlib.error, struct.error) as exc:
            errors.append(f"{rel}: {exc}")

    for name in ("buildings_6paths","units_animated","ships_and_nature"):
        file = ASE / f"{name}.aseprite"
        data = file.read_bytes()
        size,magic,frames = struct.unpack_from("<IHH",data)
        valid = (size == len(data) and magic == 0xa5e0
                 and frames == (2 if name == "units_animated" else 1))
        auxiliary[f"aseprite/{file.name}"] = {
            "header_valid": valid, "frames": frames, "bytes": size,
        }
        if not valid:
            errors.append(f"Aseprite header failure: {name}")

    report = {
        "status": "PASS" if not errors else "FAIL",
        "seed": SEED, "expected_sprite_count": 74,
        "decoded_sprite_count": len(decoded), "unit_strip_count": len(motion),
        "path_pair_count": len(pairs),
        "criteria": {
            "opaque_alpha": 255, "opaque_ratio_range": [.15,.90],
            "minimum_outline_coverage": .65,
            "outline_test": "Exact path ink on four-connected opaque boundary",
            "minimum_average_rgb_distance": minimum_distance,
            "distance_method": (
                "Mean Euclidean sRGB distance of corresponding opaque non-ink "
                "pixels, averaged equally over all six building kinds"
            ),
            "distance_scale": [0,round(math.sqrt(3*255**2),3)],
            "visual_review": "Human readability and artistic quality require visual review",
        },
        "sprites": checks, "animations": motion, "path_mean_rgb": path_means,
        "building_path_pairs": pairs, "auxiliary": auxiliary, "errors": errors,
    }
    write_json(REVIEW / "2d_validation_report.json",report)
    if errors:
        raise RuntimeError("Pixel QA failed:\n" + "\n".join(errors))
    if len(pairs) != 15:
        raise RuntimeError("Expected 15 distinct path comparisons")
    return report


def main():
    print("Generating deterministic 2D sandbox artwork...")
    print(f"Output directory: {OUT}")
    for directory in (SPRITES / "buildings", SPRITES / "units",
                      SPRITES / "ships", SPRITES / "nature", SHEETS, REVIEW, ASE):
        directory.mkdir(parents=True,exist_ok=True)
    generate_sprites()
    print(f"Generated {len(RECORDS)} sprites and {len(UNITS)} animation strips.")
    generate_sheets()
    print("Generated sprite sheets, manifest and editable Aseprite projects.")
    board_buildings()
    board_units()
    diorama()
    print("Generated three nearest-neighbor review boards.")
    report = validate()
    minimum = min(pair["average_rgb_distance"] for pair in report["building_path_pairs"])
    print(f"QA {report['status']} | 74 sprites | 15 path pairs | minimum distance {minimum:.2f}")
    print(f"Report: {REVIEW / '2d_validation_report.json'}")


if __name__ == "__main__":
    main()
