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
PLATES = [f'{i:02}' for i in range(1, 4)]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--plates', nargs='+', choices=PLATES, help='Rebuild only these plates.')
selected = set(parser.parse_args().plates or PLATES)
OUT.mkdir(parents=True, exist_ok=True)


def study(name):
    return SOURCE / (name + '.png')


if '01' in selected:
    im, d = plate('01', 'ANY HYDROGEN THRUSTER / PLASMA BOOST', 'VANILLA, INDUSTRIAL AND RESKIN  //  MODDED HYDROGEN ENGINES  //  NO NEW ENGINE BLOCKS', PRODUCT, 'NATIVE RATINGS', 'FULL EFFECTIVENESS  /  BEFORE MODIFIERS')
    rows = [('THRUSTER', 'HYDROGEN', 'WITH PLASMA', 'PLASMA DRAW'),
            ('Large Hydrogen Thruster  /  LG', '7.20 MN', '10.80 MN', '1,800 L/s'),
            ('Small Hydrogen Thruster  /  LG', '1.08 MN', '1.62 MN', '270 L/s'),
            ('Large Hydrogen Thruster  /  SG', '480 kN', '720 kN', '120 L/s'),
            ('Small Hydrogen Thruster  /  SG', '98.4 kN', '147.6 kN', '24.6 L/s'),
            ('Arcane Shuttle Main  /  SG', '480 kN', '720 kN', '120 L/s')]
    for r, row in enumerate(rows):
        y = 205 + r * 62
        if r == 1: d.line((66, y - 12, 1530, y - 12), fill=RULE, width=2)
        for c, cell in enumerate(row):
            x = 66 + (0 if c == 0 else 640 + (c - 1) * 300)
            text(d, (x, y - (6 if r and c == 2 else 0)), cell, 24 if r else 18, (CYAN if r == 0 else INK if c == 0 else GOLD if c == 2 else MUTED), r == 0 or c == 2)
    d.line((66, 590, 1530, 590), fill=RULE)
    note(d, 66, 640, '01', 'HOLD BOOST', ['Sprint (Shift) by default', '/at boost bind: any key, button or trigger'])
    note(d, 566, 640, '02', 'FULL BURN ONLY', ['Plasma joins engines at 90%+ of their thrust', 'Dampener trims stay on hydrogen'])
    note(d, 1066, 640, '03', 'READ THE EXHAUST', ['Violet plume over the native flame', 'Hydrogen again when the tanks run dry'])
    text(d, (66, 809), 'UP TO 50% MORE THRUST  /  2,000 N.s PER LITRE  /  SHIP CORE THRUST MODIFIERS STILL APPLY', 15, CYAN)
    im.save(OUT / 'boost-blueprint.png', optimize=True)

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
    im, d = plate('03', 'PLASMA STORAGE / RECOVERY CHARGING', 'BRAYTON HEAT IN  //  PLASMA OUT  //  ANY HYDROGEN ENGINE SPENDS IT', PRODUCT)
    grid(im, d, SOURCE, [
        ('charger', 'RECOVERY CHARGER', '3 x 1 x 1 LG / 1,000 L/s'),
        ('tank-lg', 'CARRIER TANK', '3 x 1 x 1 LG / 500,000 L'),
        ('reservoir', 'PLASMA RESERVOIR', '3 x 3 x 3 LG / 7,500,000 L'),
        ('tank-sg', 'SHUTTLE TANK', '5 x 3 x 3 SG / 50,000 L'),
        ('tank-small', 'SMALL TANK', '3 x 1 x 1 SG / 7,500 L')], 5,
        'CHARGER: 1 GW HEAT + 20 MW  /  CHARGES WHILE THE CIRCUIT HAS HEAT, NO STOCKPILE  /  DOCKED CRAFT FILL FIRST')
    im.save(OUT / 'storage-blueprint.png', optimize=True)

print('Wrote', len(selected), '1600x900 Workshop blueprint plates to', OUT)
