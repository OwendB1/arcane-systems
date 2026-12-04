"""Run production fuel/mode interlocks and circuit dispatch with recording SE doubles."""
from pathlib import Path
import os
import re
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


members = ''.join(member(file, signature) for file, signatures in {
    'Reactor.cs': ['private void CheckContainment()', 'public override void UpdateBeforeSimulation()'],
    'Reactor.Fuel.cs': ['private MyFixedPoint StockOf(', 'private void FuelChanged(', 'internal void ReleaseConveyors()', 'private bool HasUsableFuel()', 'private void RefreshFuelCapacity()',
                       'private double FuelUnitsPerMinute()', 'private void UpdateFuel()',
                       'private void ServiceConveyors()', 'private bool NeedsConveyorService(', 'private void ServiceInventory(', 'private void PayFuel(', 'private void RecoverResiduum()', 'private void ExportResiduum('],
    'Reactor.Safety.cs': ['private bool IsIntactController(', 'internal bool HasAdvancedController()',
                         'private bool HasIntactControllers()'],
    'Reactor.Power.cs': ['private bool CanPrepareContainment', 'internal bool NeedsStorageSupport',
                        'private float ContainmentMW', 'private double ReserveCapacityMJ', 'private void UpdatePower()'],
    'Reactor.Motion.cs': ['private void BeginShutdown()', 'private void BeginDismantling()',
                         'private void RestoreMotionState(', 'internal static bool Valid('],
    'Reactor.Thermal.cs': ['internal bool ThermalInitialized', 'private bool ThermalFuelModeReady',
                          'internal double ThermalHeatMW', 'internal double ThermalHotC', 'private bool ThermalNeedsPowerSupport',
                          'internal bool ThermalCanRun', 'private float ElectricalRatingMW',
                          'private bool ThermalCold', 'private bool ThermalManifoldPower',
                          'internal string ThermalModeTransitionHint', 'internal void RequestThermalMode(',
                          'private void UpdateThermalMode()', 'internal void ProduceThermal(',
                          'private void RefreshThermalCapacity()', 'internal ThermalOutputGrant ReserveThermalOutput(', 'internal bool ThermalAuxiliaryReady', 'internal void BeginThermalFrame()', 'internal void GrantStandaloneOutput()', 'internal void StopForLoopLoss()',
                          'internal ThermalOutputGrant DivertPropulsion(', 'private void ThermalEnabledChanged(', 'internal void CheckLoopSafety()',
                          'private void InitializeThermalRuntime()', 'internal void RecheckThermalFault()', 'internal void FailThermalRuntime()'],
}.items() for signature in signatures)
# Engine interface replacement only; all predicates and state changes are shipped code.
members = members.replace('VRage.Game.ModAPI.IMyCubeBlock', 'Block').replace('VRage.Game.ModAPI.IMyInventory', 'Inventory')
members = members.replace('VRage.Game.Entity.MyInventoryBase', 'Inventory')
members = members.replace('public override ', 'public ').replace('VRage.Game.ModAPI.GridLinkTypeEnum', 'GridLinkTypeEnum')
members = members.replace('VRage.Game.ModAPI.Ingame.MyItemType', 'MyItemType')
fuel = (SRC / 'Reactor.Fuel.cs').read_text()
members += fuel[fuel.index('        private const int ConveyorBudget'):fuel.index('        private void ServiceConveyors()')]
members += fuel[fuel.index('        private static readonly string[] Fuels'):fuel.index('        private MyReactor nativeReactor;')]
motion = (SRC / 'Reactor.Motion.cs').read_text()
state = motion[motion.index('    public enum CorePhase'):motion.index('    public sealed partial class Reactor')]
state = re.sub(r'\[Proto(?:Contract|Member\([^]]+\))\]', '', state)
session = (SRC / 'VentSession.cs').read_text()
start = session.index('thermalMode.Enabled = ') + len('thermalMode.Enabled = ')
gate = session[start:session.index('};', start) + 1]
fixture = (ROOT / 'tests/reactor-fuel-modes.cs').read_text()
fixture = fixture.replace('// CONVEYOR_CACHE', (SRC / 'ConveyorSources.cs').read_text().split('namespace ArcanePower', 1)[1].strip()[1:-1])
fixture = fixture.replace('// PRODUCTION_MEMBERS', members).replace('// PRODUCTION_STATE', state)
fixture = fixture.replace('/* TERMINAL_GATE */', gate)
loop_source = (SRC / 'ThermalSession.Loops.cs').read_text()
fixture = fixture.replace('// LOOP_FIELDS', loop_source[loop_source.index('        private readonly Dictionary'):loop_source.index('        private void AdvanceLoops')])
fixture = fixture.replace('// PRODUCTION_LOOPS', ''.join(member('ThermalSession.Loops.cs', signature)
    for signature in ('private void AdvanceLoops(', 'private static void MigrateMachineHeat('))
    + member('ThermalSession.Propulsion.cs', 'private bool IsPropulsion(')
    + member('ThermalSession.Propulsion.cs', 'private void AllocatePropulsion(')
    + member('ThermalSession.Propulsion.cs', 'private static double Checked(')
    + charger_rating()
    + member('ThermalSession.cs', 'private static void InvalidateCircuits(')
    + member('ThermalSession.Radiators.cs', 'private static void LinkRadiators()')
    + member('ThermalFlowVisuals.cs', 'private void CapturePlantFlow('))
fixture = fixture.replace('// PRODUCTION_BLOCK_CHECKS', ''.join(member('ThermalBlock.cs', signature)
    for signature in ('internal bool HardwareReady', 'internal bool Healthy', 'internal bool CircuitReady', 'internal void RecheckCircuitFault()',
                      'private void WatchCircuitChanges()', 'private void UnwatchCircuitChanges()',
                      'private void CircuitEnabledChanged(', 'private void CircuitStateChanged()', 'internal void AccountOutput()', 'internal void SetOutput('))
    + member('ThermalBlock.Radiator.cs', 'internal void InvalidateRadiatorCooling()'))
fixture = fixture.replace('// PRODUCTION_RADIATOR_FIT', ''.join(member('ThermalRadiators.cs', signature)
    for signature in ('public static Vector3D ExtensionCentre(', 'public static bool FitsExtension(')))
with tempfile.TemporaryDirectory(prefix='arcane-fuel-modes-') as folder:
    path = Path(folder) / 'check.cs'
    path.write_text(fixture)
    exe = path.with_suffix('.exe')
    subprocess.run(['mcs', '-warn:0', '-langversion:6', '-out:' + str(exe),
                    '-r:/usr/lib/mono/4.5/Facades/netstandard.dll', '-r:' + str(GAME / 'VRage.Library.dll'), '-r:' + str(GAME / 'VRage.Math.dll'),
                    str(path), str(SRC / 'ThermalPlant.cs'), str(SRC / 'ThermalLoops.cs'), str(SRC / 'ThermalNetwork.cs'),
                    str(SRC / 'ThermalFlow.cs')], check=True)
    subprocess.run(['mono', str(exe)], env={**os.environ, 'MONO_PATH': str(GAME)}, check=True)
