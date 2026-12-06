"""Asset Store key images for Bitbox UI: icon (160x160), card (420x280), cover (1950x1300).

Usage: python3 build_key_images.py <package root> <out dir>
       e.g. python3 AssetStore/source/build_key_images.py Packages/com.stefanwebb.bitbox-ui AssetStore

Pure Python, no dependencies. Everything is drawn as pixel art at a low resolution and scaled up by a
whole number, so it stays crisp. Text uses the package's own m5x7 font, read from its baked
TextMeshPro asset. Rules followed (Asset Store): the icon has no text; the card has only the title;
the cover has only the title and a tagline (dialog "text" is placeholder bars); no Unity logo, no
Editor screenshots; 24-bit PNG (no alpha).
"""
import os
import re
import struct
import sys
import zlib

PKG, OUT = sys.argv[1], sys.argv[2]

NAVY, NAVY_DARK, NAVY_LIGHT = (20, 24, 46), (14, 17, 33), (41, 54, 96)
GOLD, CREAM, WHITE, BLACK = (242, 179, 61), (244, 239, 227), (255, 255, 255), (0, 0, 0)
SHADOW, MUTED, YELLOW = (11, 13, 26), (176, 184, 214), (255, 214, 90)
BROWN, PARCHMENT, INK = (84, 50, 28), (236, 214, 160), (60, 36, 20)
GRASS, GRASS_DARK, EARTH = (120, 190, 90), (70, 130, 70), (50, 90, 55)


# ---------------------------------------------------------------- PNG I/O

def read_png(path):
    d = open(path, 'rb').read()
    i, idat = 8, b''
    while i < len(d):
        ln = struct.unpack('>I', d[i:i + 4])[0]
        t, c = d[i + 4:i + 8], d[i + 8:i + 8 + ln]
        i += 12 + ln
        if t == b'IHDR':
            w, h, _, ct = struct.unpack('>IIBB', c[:10])
        elif t == b'IDAT':
            idat += c
    raw = zlib.decompress(idat)
    bpp = {6: 4, 2: 3}[ct]
    stride, rows, prev, p = w * bpp, [], bytearray(w * bpp), 0
    for _ in range(h):
        f = raw[p]; p += 1
        line = bytearray(raw[p:p + stride]); p += stride
        for x in range(stride):
            a = line[x - bpp] if x >= bpp else 0
            b = prev[x]
            cc = prev[x - bpp] if x >= bpp else 0
            if f == 1: line[x] = (line[x] + a) & 255
            elif f == 2: line[x] = (line[x] + b) & 255
            elif f == 3: line[x] = (line[x] + ((a + b) >> 1)) & 255
            elif f == 4:
                pa, pb, pc = abs(b - cc), abs(a - cc), abs(a + b - 2 * cc)
                line[x] = (line[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else cc)) & 255
        rows.append(line); prev = line
    # list of rows of (r, g, b, a)
    return [[tuple(r[x * bpp:x * bpp + bpp]) + ((255,) if bpp == 3 else ()) for x in range(w)] for r in rows]


def write_png(path, rows):
    h, w = len(rows), len(rows[0])
    raw = b''.join(b'\x00' + bytes(v for px in r for v in px) for r in rows)

    def chunk(t, d):
        return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    with open(path, 'wb') as f:   # colour type 2: 24-bit RGB, no alpha
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0))
                + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


# ---------------------------------------------------------------- m5x7 from the TMP font asset

class PixelFont:
    def __init__(self, asset_path):
        s = open(asset_path, encoding='utf-8').read()
        self.glyphs = {}
        for m in re.finditer(r'- m_Index: (\d+)\n\s+m_Metrics:\n\s+m_Width: (-?[\d.]+)\n\s+m_Height: (-?[\d.]+)\n'
                             r'\s+m_HorizontalBearingX: (-?[\d.]+)\n\s+m_HorizontalBearingY: (-?[\d.]+)\n'
                             r'\s+m_HorizontalAdvance: (-?[\d.]+)\n\s+m_GlyphRect:\n\s+m_X: (\d+)\n\s+m_Y: (\d+)\n'
                             r'\s+m_Width: (\d+)\n\s+m_Height: (\d+)', s):
            v = [float(x) for x in m.groups()]
            self.glyphs[int(v[0])] = dict(w=int(v[1]), h=int(v[2]), bx=int(v[3]), by=int(v[4]), adv=int(v[5]),
                                          rx=int(v[6]), ry=int(v[7]))
        self.chars = {int(u): int(g) for u, g in
                      re.findall(r'm_Unicode: (\d+)\n\s+m_GlyphIndex: (\d+)', s)}
        tex = s[s.index('--- !u!28 '):]
        self.aw = int(re.search(r'm_Width: (\d+)', tex).group(1))
        self.ah = int(re.search(r'm_Height: (\d+)', tex).group(1))
        self.atlas = bytes.fromhex(re.search(r'_typelessdata: ([0-9a-f]+)', tex).group(1))
        assert len(self.atlas) == self.aw * self.ah, "expected an Alpha8 atlas"

    def width(self, text):
        return sum(self.glyphs[self.chars[ord(c)]]['adv'] for c in text)

    def draw(self, canvas, x, baseline, text, color, scale=1):
        for c in text:
            g = self.glyphs[self.chars[ord(c)]]
            for r in range(g['h']):                 # glyph rows, top to bottom
                ay = g['ry'] + (g['h'] - 1 - r)     # atlas rows run bottom-up
                for col in range(g['w']):
                    if self.atlas[ay * self.aw + g['rx'] + col] > 127:
                        canvas.rect(x + (g['bx'] + col) * scale, baseline - (g['by'] - r) * scale, scale, scale, color)
            x += g['adv'] * scale


# ---------------------------------------------------------------- drawing

class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.px = [[NAVY] * w for _ in range(h)]

    def rect(self, x, y, w, h, c):
        for yy in range(max(0, y), min(self.h, y + h)):
            row = self.px[yy]
            for xx in range(max(0, x), min(self.w, x + w)):
                row[xx] = c

    def background(self, grid=10):
        for y in range(self.h):   # vertical gradient, banded in 4px steps like a retro palette
            t = (y // 4 * 4) / max(1, self.h - 1)
            c = tuple(int(NAVY_LIGHT[i] + (NAVY_DARK[i] - NAVY_LIGHT[i]) * t) for i in range(3))
            self.px[y] = [c] * self.w
        if grid:
            for y in range(0, self.h, grid):
                for x in range(self.w):
                    self.px[y][x] = tuple(min(255, v + 8) for v in self.px[y][x])
            for x in range(0, self.w, grid):
                for y in range(self.h):
                    self.px[y][x] = tuple(min(255, v + 8) for v in self.px[y][x])

    def box(self, x, y, w, h, border, fill, t=1, radius=0, band=0, shadow=None, cut=False):
        """A PixelBox: border/top band, fill, optional rounded or cut corners and drop shadow."""
        ins = corner_insets(radius) if radius else ([t] * t if cut else [])
        r = len(ins)

        def inset(k):
            return ins[k] if k < r else ins[h - 1 - k] if h - 1 - k < r else 0
        if shadow:
            for k in range(h):
                self.rect(x + inset(k) + shadow, y + k + shadow, w - 2 * inset(k), 1, SHADOW)
        top = max(t, band)
        for k in range(h):
            io = inset(k)
            if k < top or k >= h - t:
                self.rect(x + io, y + k, w - 2 * io, 1, border)
            else:
                inner = max([io + t] + [max(inset(k - d), inset(k + d)) for d in range(1, t + 1)])
                self.rect(x + io, y + k, inner - io, 1, border)
                self.rect(x + inner, y + k, w - 2 * inner, 1, fill)
                self.rect(x + w - inner, y + k, inner - io, 1, border)

    def bars(self, x, y, widths, color, gap=4, height=2):
        """Placeholder lines of 'text'."""
        for i, bw in enumerate(widths):
            self.rect(x, y + i * (height + gap), bw, height, color)

    def blit(self, sprite, x, y, scale=1):
        for r, row in enumerate(sprite):
            for c, px in enumerate(row):
                if px[3] > 127:
                    self.rect(x + c * scale, y + r * scale, scale, scale, px[:3])

    def scaled(self, s):
        return [[px for px in row for _ in range(s)] for row in self.px for _ in range(s)]


def corner_insets(r):
    """Same curve as PixelBox.CornerInsets: pixels outside a circle of radius r - 0.5."""
    limit = (r - 0.5) ** 2
    return [sum(1 for j in range(r) if (r - j - 0.5) ** 2 + (r - i - 0.5) ** 2 > limit) for i in range(r)]


def icon(canvas, ox, oy):
    """The 16x16 Bitbox logo: a Midnight-style dialog with two lines of text and a cursor."""
    canvas.box(ox, oy, 14, 13, GOLD, NAVY, t=1, radius=2, band=4, shadow=2)
    canvas.rect(ox + 5, oy + 2, 4, 1, NAVY)       # title text
    canvas.rect(ox + 3, oy + 6, 8, 1, CREAM)      # body line 1
    canvas.rect(ox + 3, oy + 8, 4, 1, CREAM)      # body line 2
    canvas.rect(ox + 8, oy + 8, 1, 1, GOLD)       # cursor


def ground(canvas, y):
    canvas.rect(0, y, canvas.w, 1, GRASS)
    for x in range(canvas.w):
        canvas.px[y + 1][x] = GRASS if x % 5 == 1 else GRASS_DARK
    canvas.rect(0, y + 2, canvas.w, 2, GRASS_DARK)
    for x in range(0, canvas.w, 6):
        canvas.rect(x, y + 4, 1, 1, EARTH)
    canvas.rect(0, y + 5, canvas.w, canvas.h - y - 5, EARTH)


font = PixelFont(os.path.join(PKG, 'Fonts', 'm5x7 Pixel.asset'))
adventurer = read_png(os.path.join(PKG, 'Samples~', 'Speech Follow', 'Adventurer.png'))
os.makedirs(OUT, exist_ok=True)

# Icon: 20x20 at 8x. No text.
c = Canvas(20, 20)
c.background(grid=0)
icon(c, 2, 2)
write_png(os.path.join(OUT, 'icon_160x160.png'), c.scaled(8))

# Card: 210x140 at 2x. Title only.
c = Canvas(210, 140)
c.background()
bx, by, bw, bh = 16, 24, 178, 92
c.box(bx, by, bw, bh, GOLD, NAVY, t=2, radius=5, band=12, shadow=4)
c.rect(bx + bw // 2 - 14, by + 5, 28, 2, NAVY)                  # decorative title bar text
title = 'Bitbox UI'
s = 3
tw = font.width(title) * s
tx = bx + (bw - tw) // 2 - 4
base = by + 12 + (bh - 12 + 7 * s) // 2
font.draw(c, tx, base, title, CREAM, s)
c.rect(tx + tw + 4, base - 7 * s, 2 * s, 7 * s, GOLD)           # cursor block
write_png(os.path.join(OUT, 'card_420x280.png'), c.scaled(2))

# Cover: 390x260 at 5x. Title and tagline only.
c = Canvas(390, 260)
c.background()
title, tagline = 'Bitbox UI', 'Crisp pixel-art UI for Unity'
s = 5
tw = font.width(title) * s
font.draw(c, (c.w - tw) // 2, 58, title, CREAM, s)
s2 = 2
font.draw(c, (c.w - font.width(tagline) * s2) // 2, 84, tagline, GOLD, s2)
# Three styled dialogs with placeholder lines.
y0 = 98
c.box(28, y0, 104, 46, GOLD, NAVY, t=2, radius=4, band=10, shadow=3)                 # Midnight
c.rect(28 + 52 - 12, y0 + 4, 24, 2, NAVY)
c.bars(36, y0 + 17, [84, 70, 48], CREAM)
c.box(144, y0 + 8, 104, 40, BLACK, WHITE, t=1, band=9, shadow=3)                     # Sierra
c.rect(150, y0 + 11, 26, 2, WHITE)
c.bars(150, y0 + 22, [88, 76, 40], BLACK)
c.box(260, y0, 104, 46, BROWN, PARCHMENT, t=2, band=11, shadow=3, cut=True)          # Fantasy
c.rect(268, y0 + 4, 30, 3, PARCHMENT)
c.bars(268, y0 + 18, [84, 64, 72], INK)
# Ground, adventurer and LucasArts-style speech (placeholder bars) above their head.
ground(c, 226)
ax, ay = 176, 226 - 48
c.blit(adventurer, ax, ay, 2)
c.bars(ax - 22, ay - 16, [76], YELLOW, height=3)
c.bars(ax - 10, ay - 9, [52], YELLOW, height=3)
write_png(os.path.join(OUT, 'cover_1950x1300.png'), c.scaled(5))

print('wrote icon_160x160.png, card_420x280.png, cover_1950x1300.png to', OUT)
