"""Shared 1600x900 cyan-on-navy Workshop plate template.

Matches the layout Arcane Power's compose_workshop_blueprints.py established, so
every Arcane Systems gallery reads as one technical series.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

SANS = '/usr/share/fonts/nerd-fonts/Overpass/OverpassNerdFont-ExtraBold.otf'
MONO = '/usr/share/fonts/liberation-mono-fonts/LiberationMono-Regular.ttf'
INK = '#d3f2ff'
CYAN = '#64c8ed'
MUTED = '#83a9be'
GOLD = '#e5bc72'
RULE = '#315a70'
NAVY = '#081e30'
BAND = '#0a2235'


def text(draw, pos, value, size=22, color=INK, bold=False):
    draw.text(pos, value, font=ImageFont.truetype(SANS if bold else MONO, size), fill=color)


def plate(number, title, subtitle, product, source='BLENDER MODEL STUDY', scale='ORTHOGRAPHIC  /  NOT TO SCALE'):
    im = Image.new('RGB', (1600, 900), NAVY)
    d = ImageDraw.Draw(im)
    for x in range(0, 1600, 40): d.line((x, 0, x, 900), fill='#102d41', width=1)
    for y in range(0, 900, 40): d.line((0, y, 1600, y), fill='#102d41', width=1)
    d.rectangle((24, 24, 1576, 876), outline=RULE, width=1)
    d.rectangle((24, 24, 1576, 146), fill=BAND)
    text(d, (50, 39), 'ODB / ARCANE SYSTEMS', 18, CYAN)
    text(d, (1210, 39), 'TECHNICAL SERIES / ' + number, 17, MUTED)
    text(d, (48, 65), title, 44, bold=True)
    text(d, (50, 117), subtitle, 17, MUTED)
    d.line((50, 151, 1550, 151), fill=CYAN, width=2)
    d.rectangle((25, 839, 1575, 875), fill=BAND)
    text(d, (50, 848), product.upper() + '  /  ' + source, 16, CYAN)
    text(d, (1020, 848), scale, 16, MUTED)
    return im, d


def model(im, path, rect):
    img = Image.open(Path(path)).convert('RGBA')
    box = img.getbbox()
    if box: img = img.crop(box)
    x, y, w, h = rect
    img.thumbnail((w, h), Image.Resampling.LANCZOS)
    im.paste(img, (int(x + (w - img.width) / 2), int(y + (h - img.height) / 2)), img)


def note(d, x, y, number, title, lines):
    text(d, (x, y), number, 21, GOLD)
    text(d, (x + 48, y - 3), title, 25, bold=True)
    for index, line in enumerate(lines): text(d, (x + 48, y + 35 + index * 28), line, 18, MUTED)


def callout(d, x, y, headline, line, width=495):
    d.rectangle((x, y, x + width, y + 71), outline=GOLD, width=1)
    text(d, (x + 20, y + 14), headline, 22, GOLD, True)
    text(d, (x + 20, y + 43), line, 15, MUTED)


def grid(im, d, source, parts, columns, footnote=''):
    rows = (len(parts) + columns - 1) // columns
    width, height = 1500 / columns, 615 / rows
    for index, (name, label, detail) in enumerate(parts):
        x, y = 50 + (index % columns) * width, 177 + (index // columns) * height
        model(im, Path(source) / (name + '.png'), (x + 10, y, width - 30, height - 88))
        d.line((x + 12, y + height - 81, x + width - 20, y + height - 81), fill=RULE)
        text(d, (x + 16, y + height - 71), label, 21 if columns < 4 else 19, GOLD, True)
        text(d, (x + 16, y + height - 38), detail, 16 if columns < 4 else 14, MUTED)
    if footnote: text(d, (62, 809), footnote, 15, CYAN)
