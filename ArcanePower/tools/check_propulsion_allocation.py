"""Run the production propulsion heat rule (backlog first, then live circuit heat) against doubles."""
from pathlib import Path
import os
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / 'ArcanePower/src/Data/Scripts/ArcanePower'
GAME = Path.home() / '.local/share/Steam/steamapps/common/SpaceEngineers/Bin64'


def charger_rating():
    """The production charger rating line, so the checks follow the shipped constant."""
    source = (SRC / 'ThermalSession.Propulsion.cs').read_text()
    return next(line for line in source.splitlines() if 'const double ChargerMJ' in line) + '\n'


def member(file, signature):
    source = (SRC / file).read_text()
    start = source.index(signature)
    end = source.index('{', start) + 1
    depth = 1
    while depth:
        depth += (source[end] == '{') - (source[end] == '}')
        end += 1
    return source[start:end] + '\n'


propulsion = 'ThermalSession.Propulsion.cs'
allocate = (member(propulsion, 'private bool IsPropulsion(')
            + member(propulsion, 'private static double Checked(')
            + charger_rating()
            + member(propulsion, 'private void AllocatePropulsion(')).replace('private void AllocatePropulsion(', 'public void AllocatePropulsion(')
divert = member('Reactor.Thermal.cs', 'internal ThermalOutputGrant DivertPropulsion(').replace('internal ', 'public ')
fixture = (ROOT / 'tests/propulsion-allocation.cs').read_text()
fixture = fixture.replace('// PRODUCTION_ALLOCATE', allocate).replace('// PRODUCTION_DIVERT', divert)
with tempfile.TemporaryDirectory(prefix='arcane-propulsion-') as folder:
    path = Path(folder) / 'check.cs'
    path.write_text(fixture)
    exe = path.with_suffix('.exe')
    subprocess.run(['mcs', '-warn:0', '-langversion:6', '-out:' + str(exe),
                    '-r:/usr/lib/mono/4.5/Facades/netstandard.dll', '-r:' + str(GAME / 'VRage.Library.dll'), '-r:' + str(GAME / 'VRage.Math.dll'),
                    str(path), str(SRC / 'ThermalPlant.cs'), str(SRC / 'ThermalLoops.cs'), str(SRC / 'ThermalNetwork.cs'),
                    str(SRC / 'ThermalFlow.cs')], check=True)
    subprocess.run(['mono', str(exe)], env={**os.environ, 'MONO_PATH': str(GAME)}, check=True)
