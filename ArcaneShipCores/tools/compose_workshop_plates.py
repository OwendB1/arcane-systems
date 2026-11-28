"""Typeset Arcane Cores Workshop gallery plates from the shipped profile data.

Every number on the class and module plates is read from src/Data, so rerun this
after changing a profile:
    python3 ArcaneShipCores/tools/compose_workshop_plates.py [--plates 01 03]
"""
import argparse
import sys
import xml.etree.ElementTree as ET
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT.parent / 'tools'))
from workshop_plates import CYAN, GOLD, INK, MUTED, RULE, callout, note, plate, text  # noqa: E402

DATA = ROOT / 'src/Data'
TEXTURES = ROOT / 'src/Textures'
OUT = ROOT / 'workshop/images'
PRODUCT = 'Arcane Cores'
DATA_SOURCE = 'PROFILE DATA SHEET'
DATA_NOTE = 'VALUES READ FROM SHIPPED XML'
PLATES = [f'{i:02}' for i in range(1, 7)]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--plates', nargs='+', choices=PLATES, help='Rebuild only these plates.')
selected = set(parser.parse_args().plates or PLATES)
OUT.mkdir(parents=True, exist_ok=True)


def hex_rgb(value):
    return tuple(int(value[i:i + 2], 16) for i in (1, 3, 5))


def blocks():
    """SubtypeId -> (cube size, overlay icon) from the shipped block definitions."""
    found = {}
    for path in (DATA / 'CubeBlocks').rglob('*.sbc'):
        for block in ET.parse(path).getroot().iter('Definition'):
            subtype = block.findtext('Id/SubtypeId')
            icons = [icon.text.split('\\')[-1] for icon in block.findall('Icon')]
            size = block.findtext('CubeSize')
            # Utility cores carry only the block render; use the plain hull silhouette.
            overlay = next((icon for icon in reversed(icons) if 'Grid' not in icon), size + 'Ship_Basic.png')
            found[subtype] = (size, overlay)
    return found


BLOCKS = blocks()


def profile(subtype):
    path = next(DATA.glob('Cores/*/' + subtype + '.xml'))
    return ET.parse(path).getroot()


def number(value, digits=0):
    value = float(value)
    return f'{value:,.{digits}f}' if digits or value != int(value) else f'{int(value):,}'


def factor(value):
    return 'x' + ('%g' % float(value))


def limit(root, *names):
    for block_limit in root.findall('BlockLimits'):
        if block_limit.findtext('Name') in names:
            directions = [d.text[0] for d in block_limit.findall('AllowedDirections')]
            count = int(block_limit.findtext('MaxCount'))
            return count, '/'.join(directions)
    return None


def class_rows(root):
    g = root.findtext
    static = g('MobilityType') == 'Static'
    size = BLOCKS.get(g('SubtypeId'), ('Large',))[0]
    low, high = int(g('MinBlocks') or 0), int(g('MaxBlocks') or -1)
    rows = [('GRID', ('Static ' if static else '') + size),
            ('BLOCKS', f'{low:,} - ' + (f'{high:,}' if high > 0 else 'no cap')),
            ('MASS', number(float(g('MaxMass')) / 1000) + ' t'),
            ('PCU', number(g('MaxPCU')))]
    if not static:
        speed = '%d%%' % round(float(g('SpeedModifiers/MaxSpeed')) * 100)
        if g('SpeedBoostEnabled') == 'true':
            speed += ' / overspeed %d%%' % round(float(g('SpeedModifiers/MaxBoost')) * 100)
        rows.append(('SPEED', speed))
        rows.append(('THRUST', factor(g('Modifiers/ThrusterForce')) + '  gyro ' + factor(g('Modifiers/GyroForce'))))
    else:
        rows.append(('INDUSTRY', 'refine ' + factor(g('Modifiers/RefineSpeed')) + '  asm ' + factor(g('Modifiers/AssemblerSpeed'))))
    passive = float(g('PassiveDefenseModifiers/Bullet'))
    defense = 'taken ' + factor(passive)
    if g('EnableActiveDefenseModifiers') == 'true':
        defense += ' / active ' + factor(g('ActiveDefenseModifiers/Bullet'))
    rows.append(('DAMAGE', defense))
    weapons = limit(root, 'Weapons')
    drills = limit(root, 'Drills')
    if drills and drills[0] > 0:
        rows.append(('DRILLS', str(drills[0]) + (' ' + drills[1] if drills[1] else '')))
    elif weapons:
        rows.append(('WEAPONS', str(weapons[0]) + (' ' + weapons[1] if weapons[1] else ' any')))
    else:
        rows.append(('WEAPONS', 'PDC only'))
    ownership = []
    if int(g('MaxPerFaction') or -1) > 0: ownership.append(g('MaxPerFaction') + '/faction')
    if int(g('MaxPerPlayer') or -1) > 0: ownership.append(g('MaxPerPlayer') + '/player')
    rank = g('MinFactionRank')
    if rank and rank != 'None': ownership.append(rank)
    rows.append(('LIMIT', ', '.join(ownership) or 'open'))
    if g('PowerOverclockEnabled') == 'true':
        rows.append(('OVERCLOCK', factor(g('PowerOverclockMultiplier')) + ' power'))
    return rows


def ink_icon(name, size):
    """Re-ink a white/orange icon in the plate palette: white -> ink, orange arc -> translucent cyan."""
    img = Image.open(TEXTURES / name).convert('RGBA')
    ink = hex_rgb(INK)
    out = Image.new('RGBA', img.size)
    src, dst = img.load(), out.load()
    for y in range(img.height):
        for x in range(img.width):
            r, g, b, a = src[x, y]
            if not a: continue
            if r - b > 90: dst[x, y] = hex_rgb(CYAN) + (int(a * .38),)
            elif r + g + b < 120: dst[x, y] = hex_rgb(CYAN) + (a,)
            else: dst[x, y] = ink + (a,)
    out.thumbnail((size, size), Image.Resampling.LANCZOS)
    return out


def duotone(name, size):
    """Map a rendered block icon onto the navy-to-cyan blueprint ramp."""
    img = Image.open(TEXTURES / name).convert('RGBA')
    grey = img.convert('L')
    dark, light = hex_rgb('#0d3550'), hex_rgb(INK)
    ramp = Image.merge('RGB', [grey.point(lambda v, c=c: int(dark[c] + (light[c] - dark[c]) * v / 255)) for c in range(3)])
    ramp.putalpha(img.getchannel('A'))
    return ramp.resize((size, size), Image.Resampling.LANCZOS)


def class_plate(number_, title, subtitle, filename, subtypes, footnote):
    if number_ not in selected: return
    im, d = plate(number_, title, subtitle, PRODUCT, DATA_SOURCE, DATA_NOTE)
    width = 1500 / len(subtypes)
    for index, subtype in enumerate(subtypes):
        root = profile(subtype)
        x = 50 + index * width
        if index: d.line((x - 4, 190, x - 4, 790), fill=RULE, width=1)
        icon = ink_icon(BLOCKS[subtype][1], 150)
        im.paste(icon, (int(x + (width - icon.width) / 2), 180), icon)
        name = root.findtext('UniqueName').replace(' Grid Class', '').replace(' Class', '').upper()
        text(d, (x + 18, 345), name, 26, GOLD, True)
        for row, (key, value) in enumerate(class_rows(root)):
            y = 392 + row * 39
            text(d, (x + 18, y), key, 13, CYAN)
            text(d, (x + 18, y + 16), value, 16 if width > 400 else 15, INK)
    text(d, (62, 809), footnote, 15, CYAN)
    im.save(OUT / filename, optimize=True)


class_plate('01', 'LIGHT COMBAT / SMALL-GRID STRIKE', 'FIXED-FORWARD WEAPONS  //  HIGH SPEED  //  LOW MASS', 'light-combat-blueprint.png',
            ['Interceptor_Core', 'Fighter_Core', 'Gunship_Core'],
            'SPEED IS A SHARE OF WORLD MAX  /  DAMAGE x < 1 MEANS LESS DAMAGE TAKEN  /  F = FORWARD-ONLY PLACEMENT')
class_plate('02', 'CAPITAL COMBAT / FLEET LINE', 'FRONTLINE  //  LONG RANGE  //  BACKBONE  //  BROADSIDE', 'capital-combat-blueprint.png',
            ['Frigate_Core', 'Destroyer_Core', 'Cruiser_Core', 'Battleship_Core'],
            'WEAPON DIRECTIONS: F FORWARD  L LEFT  R RIGHT  U UP  D DOWN  /  BUILD-PREVIEW ARROWS SHOW WHAT IS ALLOWED')
class_plate('03', 'UTILITY / LOGISTICS + INDUSTRY', 'CARGO  //  CONSTRUCTION  //  DIRECTIONAL MINING', 'utility-blueprint.png',
            ['Courier_Core', 'Utility_Core', 'Extractor_Core', 'Harvester_Core'],
            'UTILITY CORES CARRY PDC ONLY  /  DRILL DIRECTIONS: F FORWARD  D DOWN')
class_plate('04', 'STATIONS / FIXED INFRASTRUCTURE', 'REMOTE POSTS  //  FORWARD BASES  //  FACTION HEADQUARTERS', 'stations-blueprint.png',
            ['Outpost_Core', 'Stronghold_Core', 'Citadel_Core'],
            'STATIC GRIDS  /  STRONGHOLD AND CITADEL SUPPORT A SAFE ZONE  /  CITADEL IS FOUNDER-GATED')

LABELS = {
    'ThrusterForce': 'thrust', 'ThrusterEfficiency': 'thrust eff.', 'GyroForce': 'gyro',
    'GyroEfficiency': 'gyro eff.', 'MaxSpeed': 'speed', 'MaxBoost': 'overspeed', 'BoostDuration': 'overspeed time',
    'BoostCoolDown': 'overspeed cooldown', 'PowerProducersOutput': 'power', 'AssemblerSpeed': 'assembly',
    'RefineSpeed': 'refine speed', 'RefineEfficiency': 'refine yield', 'DrillHarvestMultiplier': 'drill yield',
    'ActiveDefenseDuration': 'active def. time', 'ActiveDefenseCooldown': 'active def. cooldown',
}


def module_lines(root):
    perks, costs, damage = [], [], {}
    for modifier in root.findall('Modifiers'):
        stat, value, kind = modifier.findtext('Stat'), float(modifier.findtext('Value')), modifier.findtext('ModifierType')
        if 'Damage' in stat:
            if 'Environment' not in stat: damage.setdefault(value, []).append(stat)
            continue
        if stat not in LABELS: continue
        label = '%s %+d%%' % (LABELS[stat], round(value * 100)) if kind == 'Additive' else '%s x%g' % (LABELS[stat], value)
        good = value < 1 if 'CoolDown' in stat or 'Cooldown' in stat else (value > 0 if kind == 'Additive' else value > 1)
        (perks if good else costs).append(label)
    for value, stats in damage.items():
        (perks if value < 1 else costs).append('damage taken x%g' % value)
    for block_limit in root.findall('BlockLimitModifiers'):
        value = int(float(block_limit.findtext('Value')))
        (perks if value > 0 else costs).append('%s %+d' % (block_limit.findtext('BlockLimitName').lower(), value))
    return perks, costs


if '05' in selected:
    im, d = plate('05', 'UPGRADE MODULES / SPECIALIZE THE ROLE', 'LARGE + SMALL GRID  //  LIMITED PER PROFILE  //  EVERY GAIN HAS A COST', PRODUCT, DATA_SOURCE, DATA_NOTE)
    for i, (icon, label) in enumerate([('LargeGridUpgrade.png', 'LARGE GRID'), ('SmallGridUpgrade.png', 'SMALL GRID')]):
        image = duotone(icon, 210)
        im.paste(image, (90, 190 + i * 300), image)
        text(d, (96, 412 + i * 300), label + ' MODULE', 18, GOLD, True)
    d.line((390, 185, 390, 805), fill=RULE, width=2)
    for row, name in enumerate(['Combat', 'Economy', 'Handling', 'Harvester', 'OverDrive']):
        root = ET.parse(DATA / 'UpgradeModules' / ('GridCore_Module_' + name + '.xml')).getroot()
        perks, costs = module_lines(root)
        y = 182 + row * 122
        text(d, (425, y), root.findtext('UniqueName').replace(' Upgrade Module', '').upper(), 24, INK, True)
        text(d, (640, y + 4), '+  ' + ' / '.join(perks[:4]), 16, CYAN)
        if perks[4:]: text(d, (640, y + 30), '   ' + ' / '.join(perks[4:8]), 16, CYAN)
        text(d, (640, y + 58), '-  ' + (' / '.join(costs[:4]) or 'none'), 16, GOLD)
        if row < 4: d.line((425, y + 104, 1545, y + 104), fill=RULE)
    im.save(OUT / 'upgrade-modules-blueprint.png', optimize=True)

if '06' in selected:
    im, d = plate('06', 'SHIP CORE / CLASS CONTROL', 'ONE MAIN CORE  //  WHOLE GRID GROUP  //  LIMITS YOU CAN SEE', PRODUCT, 'SHIP CORE FRAMEWORK', 'ICONS FROM THE SHIPPED BLOCKS')
    for i, (icon, label) in enumerate([('LargeGridCore.png', 'LARGE GRID CORE'), ('SmallGridCore.png', 'SMALL GRID CORE')]):
        image = duotone(icon, 330)
        im.paste(image, (70 + i * 420, 210), image)
        text(d, (90 + i * 420, 560), label, 21, GOLD, True)
    text(d, (90, 610), str(len(list(DATA.glob('Cores/*/*.xml')))) + ' PROFILES / COMBAT / UTILITY / STATIONS', 16, CYAN)
    d.line((900, 185, 900, 805), fill=RULE, width=2)
    note(d, 935, 200, '01', 'THE CORE PICKS THE ROLE', ['First valid core becomes main', 'Backups must match its orientation', 'Failover keeps the class alive'])
    note(d, 935, 361, '02', 'THE WHOLE GROUP COUNTS', ['Rotors, pistons and connectors join', 'Blacklisted pairings block bypasses', 'Per-player and per-faction caps'])
    note(d, 935, 522, '03', 'READ THE LIMITS', ['Build-preview HUD + direction arrows', '/core limits and the status LCD', 'Over-limit blocks shut off or break'])
    callout(d, 935, 718, 'THE CORE DEFINES THE SHIP.', 'Choose the role before you weld the hull.', 590)
    im.save(OUT / 'ship-core-blueprint.png', optimize=True)

print('Wrote', len(selected), '1600x900 Workshop plates to', OUT)
