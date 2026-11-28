"""Typeset the Blender blueprint studies into Arcane Thrusters Workshop gallery plates.

Render the studies first with assets/render_workshop_blueprints.py.
"""
import argparse
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT.parent / 'tools'))
from workshop_plates import CYAN, GOLD, INK, MUTED, RULE, callout, grid, model, note, plate, text  # noqa: E402

SOURCE = ROOT / '.cache/workshop-blueprints'
OUT = ROOT / 'workshop/images'
PRODUCT = 'Arcane Thrusters'
PLATES = [f'{i:02}' for i in range(1, 6)]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--plates', nargs='+', choices=PLATES, help='Rebuild only these plates.')
selected = set(parser.parse_args().plates or PLATES)
OUT.mkdir(parents=True, exist_ok=True)


def study(name):
    return SOURCE / (name + '.png')


if '01' in selected:
    im, d = plate('01', 'SHIP MAIN / DUAL-MODE DRIVE', 'HYDROGEN BASELINE  //  PLASMA BOOST  //  STEERABLE BELL', PRODUCT)
    model(im, study('ship-main'), (40, 172, 930, 615))
    text(d, (67, 805), 'EXPOSED MOUNT / 3 x 3 x 3 LG / CENTRED REAR CONVEYOR', 15, CYAN)
    d.line((992, 185, 992, 802), fill=RULE, width=2)
    note(d, 1030, 206, '01', 'TWO PROPELLANT STATES', ['7.2 MN on ordinary hydrogen', '10.8 MN with plasma at 1,800 L/s', 'Hold Sprint (Shift) to burn plasma'])
    note(d, 1030, 367, '02', 'STEERABLE BELL', ['Gimbals with ship steering', 'Plume follows the rim', 'Airtight hull mount, same rating'])
    note(d, 1030, 528, '03', 'READ THE COLOUR', ['Ice blue: hydrogen', 'Violet, pale core: plasma', 'Back to blue when the tank runs dry'])
    callout(d, 1030, 718, 'THE TANK SETS THE CLOCK.', 'Plasma lasts only as long as the field holds.')
    im.save(OUT / 'ship-main-blueprint.png', optimize=True)

if '02' in selected:
    im, d = plate('02', 'SHUTTLE MAIN / SMALL-GRID DRIVE', 'CARRIER-CHARGED  //  FINITE BOOST  //  HYDROGEN RETURN', PRODUCT)
    model(im, study('shuttle'), (45, 177, 740, 460))
    model(im, study('shuttle-hull'), (815, 177, 740, 460))
    text(d, (66, 635), 'EXPOSED / REAR MOUNT', 23, GOLD, True)
    text(d, (824, 635), 'HULL MOUNT / AIRTIGHT', 23, GOLD, True)
    note(d, 65, 692, '01', '480 kN / 720 kN', ['Hydrogen baseline / full plasma boost', '3 x 3 x 5 small cells, separate tank'])
    note(d, 824, 692, '02', 'ABOUT 7 MIN OF BOOST', ['Per full 50,000 L tank at 120 L/s', 'Falls back to hydrogen, dampeners included'])
    im.save(OUT / 'shuttle-blueprint.png', optimize=True)

if '03' in selected:
    im, d = plate('03', 'VACUUM + ATMOSPHERIC / SPECIALISTS', 'HYDROGEN BASE  //  PLASMA BOOST  //  THRUST FOLLOWS LOCAL AIR DENSITY', PRODUCT)
    model(im, study('vacuum'), (45, 172, 740, 430))
    model(im, study('atmospheric'), (815, 172, 740, 430))
    text(d, (66, 605), 'VACUUM TRIPLE / THREE LONG BELLS', 22, GOLD, True)
    text(d, (824, 605), 'ATMOSPHERIC LANDER / SHORT BELL', 22, GOLD, True)
    rows = [('RATED THRUST', 'VACUUM', 'HALF AIR', 'DENSE AIR'),
            ('Vacuum Triple', '8.64 MN', '7.20 MN', '5.76 MN'),
            ('Ship Main', '7.20 MN', '7.20 MN', '7.20 MN'),
            ('Atmospheric Lander', '5.76 MN', '7.20 MN', '8.64 MN')]
    for r, row in enumerate(rows):
        y = 660 + r * 36
        if r == 1: d.line((66, y - 6, 1530, y - 6), fill=RULE)
        for c, cell in enumerate(row):
            x = 66 + (0 if c == 0 else 420 + (c - 1) * 370)
            text(d, (x, y), cell, 19 if r else 17, (CYAN if r == 0 else INK if c == 0 else MUTED), r == 0)
    text(d, (66, 809), 'HYDROGEN RATINGS  /  HOLD SPRINT (SHIFT) TO ADD UP TO 50% OF CURRENT THRUST ON PLASMA', 15, CYAN)
    im.save(OUT / 'specialists-blueprint.png', optimize=True)

if '04' in selected:
    im, d = plate('04', 'PLASMA STORAGE / RECOVERY CHARGING', 'BRAYTON HEAT IN  //  PLASMA OUT  //  ANY ENGINE SPENDS IT', PRODUCT)
    grid(im, d, SOURCE, [
        ('charger', 'RECOVERY CHARGER', '3 x 1 x 1 LG / 1,000 L/s / 1 GW heat + 20 MW'),
        ('tank-lg', 'CARRIER TANK', '3 x 1 x 1 LG / 500,000 L plasma'),
        ('tank-sg', 'SHUTTLE TANK', '5 x 3 x 3 SG / 50,000 L plasma')], 3,
        'BACKLOG FIRST, THEN LIVE CIRCUIT HEAT  /  2 MN PER GW AT THE NOZZLE  /  FIELD POWER HOLDS THE CHARGE')
    im.save(OUT / 'storage-blueprint.png', optimize=True)

if '05' in selected:
    im, d = plate('05', 'HULL MOUNTS / SEALED FAMILY', 'FLUSH ARMOR FACE  //  AIRTIGHT WHEN WELDED  //  SAME RATINGS AS EXPOSED', PRODUCT)
    grid(im, d, SOURCE, [
        ('shuttle-hull', 'SHUTTLE MAIN', '3 x 3 x 5 SG'),
        ('ship-main-hull', 'SHIP MAIN', '3 x 3 x 3 LG'),
        ('vacuum-hull', 'VACUUM TRIPLE', '3 x 3 x 4 LG'),
        ('atmospheric-hull', 'ATMO LANDER', '3 x 3 x 2 LG')], 4,
        'G > ARCANE SYSTEMS > SHIP MAIN (+)  /  SCROLL FOR ALL EIGHT EXPOSED AND HULL MOUNTS')
    im.save(OUT / 'hull-mounts-blueprint.png', optimize=True)

print('Wrote', len(selected), '1600x900 Workshop blueprint plates to', OUT)
