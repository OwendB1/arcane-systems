using System;
using System.Collections.Generic;

namespace ArcanePower
{
    public sealed partial class ThermalSession
    {
        // Rotary joint endpoints depend only on the owner whose access is tested.
        // Sources with the same owner share one snapshot per frame (read-only).
        private readonly Dictionary<long, List<ThermalEndpoint>> rotarySnapshots = new Dictionary<long, List<ThermalEndpoint>>();
        private readonly List<ThermalBlock> circuitMachines = new List<ThermalBlock>();

        private readonly List<Reactor> nearbySources = new List<Reactor>();
        private readonly List<ThermalEndpoint> circuitInputs = new List<ThermalEndpoint>();
        private readonly List<ThermalBlock> bank = new List<ThermalBlock>();
        private readonly List<ThermalUnit> units = new List<ThermalUnit>();

        private void AdvanceLoops(Reactor source, HashSet<long> claimed)
        {
            var state = source.Motion.Thermal;
            if (state.Faulted) source.StopForLoopLoss();
            bool running = source.ThermalCanRun;
            var endpoints = circuitInputs;
            endpoints.Clear();
            endpoints.Add(source.ThermalEndpoint());
            long owner = source.Block.OwnerId;
            List<ThermalEndpoint> rotary;
            if (!rotarySnapshots.TryGetValue(owner, out rotary))
                rotarySnapshots[owner] = rotary = ThermalPipeJoint.Snapshot(owner);
            var grids = ThermalNetwork.ConnectedGrids(source.Block.CubeGrid.EntityId, rotary);
            // Only machines on the connected grids, in the same entity-id order
            // as a scan of every machine in the world.
            circuitMachines.Clear();
            nearbySources.Clear();
            foreach (long grid in grids)
            {
                var reactors = VentSession.OnGrid(grid);
                if (reactors != null) nearbySources.AddRange(reactors);
                List<ThermalBlock> local;
                if (machinesByGrid.TryGetValue(grid, out local)) circuitMachines.AddRange(local);
            }
            if (grids.Count > 1) circuitMachines.Sort(ById);
            foreach (var machine in circuitMachines)
                if (!machine.Block.Closed) endpoints.Add(machine.Endpoint(owner));
            nearbySources.Sort((a, b) => a.Id.CompareTo(b.Id));
            foreach (var other in nearbySources)
                if (other != source && other.ThermalInitialized)
                    endpoints.Add(other.ThermalEndpoint());
            foreach (var joint in rotary)
                if (grids.Contains(joint.GridId)) endpoints.Add(joint);
            AddPropulsionPorts(endpoints, grids, source.Block.OwnerId);
            ThermalCircuitCache graph;
            bool rebuilt = !circuitGraphs.TryGetValue(source.Id, out graph) || !graph.Matches(endpoints);
            var previous = graph;
            if (rebuilt)
                circuitGraphs[source.Id] = graph = new ThermalCircuitCache(endpoints);
            endpoints = graph.Nodes;
            var network = graph.Network;
            var circuits = graph.Circuits;
            // Fault flags are runtime results, not topology inputs. Retry only
            // when this circuit's physical members changed (or on first load),
            // so a recurring accounting fault cannot reset itself every tick.
            if (rebuilt)
                for (int index = 0; index < circuits.Length; index++)
                    if (circuits[index].Ready && graph.CircuitChanged(previous, index))
                    {
                        source.RecheckThermalFault();
                        foreach (var endpoint in circuits[index].Nodes)
                        {
                            ThermalBlock machine;
                            if (!Blocks.TryGetValue(endpoint.Id, out machine)) continue;
                            machine.RecheckCircuitFault();
                            foreach (var panel in machine.RadiatorPanels) panel.RecheckCircuitFault();
                        }
                    }
            double allocation = ThermalLoops.Allocation(source.ThermalHeatMW);
            double availableHeatMW = 0;
            for (int index = 0; index < circuits.Length; index++)
            {
                var circuit = circuits[index];
                var loop = state.Loops[index];
                loop.NetMW = loop.CoolingMW = loop.PotentialCoolingMW = 0;
                loop.Connected = circuit.Ready;
                loop.Diagnostic = circuit.Diagnostic ?? "Circuit ready";
                if (!loop.Connected) continue;
                bank.Clear();
                units.Clear();
                ThermalBlock host = null;
                foreach (var endpoint in circuit.Nodes)
                {
                    ThermalBlock machine;
                    if (!Blocks.TryGetValue(endpoint.Id, out machine)) continue;
                    if (claimed.Contains(endpoint.Id))
                    { loop.Connected = false; loop.Diagnostic = "Circuit machinery is allocated to another source"; break; }
                    if (machine.Fault != null)
                    { loop.Connected = false; loop.Diagnostic = machine.Spec.Kind + " fault: " + machine.Fault; break; }
                    foreach (var panel in machine.RadiatorPanels)
                        if (panel.Fault != null)
                        { loop.Connected = false; loop.Diagnostic = "Radiator panel fault: " + panel.Fault; break; }
                    if (!loop.Connected) break;
                    bank.Add(machine);
                    if (machine.Spec.Kind != ThermalKind.Pipe) units.Add(machine.Unit());
                    foreach (var panel in machine.RadiatorPanels) units.Add(panel.Unit());
                    if (machine.Spec.Kind == ThermalKind.Train) host = machine;
                }
                if (!loop.Connected) continue;
                var plan = ThermalMath.Dispatch(allocation, source.ThermalHotC, units);
                if (host == null || plan.AcceptedMW <= 0)
                {
                    loop.Diagnostic = plan.Limit;
                    loop.Connected = false;
                    continue;
                }
                foreach (var machine in bank)
                {
                    claimed.Add(machine.Entity.EntityId); machine.SourceId = source.Id;
                    // Once attached, fold old distributed inventories into this
                    // circuit. Clearing the old store makes migration idempotent.
                    MigrateMachineHeat(machine, loop);
                    foreach (var panel in machine.RadiatorPanels) MigrateMachineHeat(panel, loop);
                }
                loop.NetMW = plan.NetMW;
                state.SupportedMW += loop.NetMW;
                availableHeatMW += plan.AcceptedMW;
                host.RotorLoad = plan.NetMW > 0 ? ThermalMath.Clamp(loop.OutputMW / plan.NetMW, 0, 1) : 0;
                host.RotorHotC = source.ThermalHotC;
                // Environmental capacity never depends on electrical load.
                // Turbine auxiliaries are included in net efficiency. During
                // cooldown the existing containment supply supports active fans.
                foreach (var cooler in bank)
                {
                    bool air = cooler.Spec.Kind == ThermalKind.AirCooler;
                    if (!air && cooler.Spec.Kind != ThermalKind.Radiator && cooler.Spec.Kind != ThermalKind.HullRadiator) continue;
                    cooler.CoolingConnected = true;
                    cooler.CoolingPowered = !air || source.ThermalAuxiliaryReady;
                    double potential = cooler.Unit().CoolingMW;
                    loop.PotentialCoolingMW += potential;
                    if (cooler.CoolingPowered) loop.CoolingMW += potential;
                }
                double rejected = ThermalMath.CoolCircuit(loop, loop.CoolingMW);
                state.CoolingMW += loop.CoolingMW;
                state.RejectedMW += rejected;
                foreach (var cooler in bank)
                    if (cooler.CoolingConnected && cooler.CoolingPowered)
                        cooler.CoolingRejectedMW = loop.CoolingMW > 0
                            ? rejected * cooler.Unit().CoolingMW / loop.CoolingMW : 0;
                loop.Diagnostic = loop.CoolingMW <= 0 && bank.Exists(machine => machine.Spec.Kind == ThermalKind.AirCooler && !machine.CoolingPowered)
                    ? "Active coolers waiting for reactor auxiliary power"
                    : loop.CoolingMW + .001 < loop.RequiredCoolingMW
                    ? "Cooling below output; cooling backlog is accumulating"
                    : loop.CoolingMW + .001 < loop.NetMW
                    ? "Ready at current load; cooling below maximum output" : plan.Limit;
                // Propulsion runs after rejection, so it only receives backlog the
                // coolers could not remove, then live heat while the reactor runs.
                ThermalOutputGrant grant = running ? source.ReserveThermalOutput(loop, plan.AcceptedMW, plan.Efficiency) : null;
                AllocatePropulsion(source, circuit, loop, ref grant);
                if (running)
                {
                    host.OutputGrant = grant;
                    host.OutputGrantMW = host.OutputGrant == null ? 0 : host.OutputGrant.MaximumMW;
                }
                if (captureFlow)
                    CapturePlantFlow(source, circuit, bank, plan, Math.Max(host.RotorLoad, rejected > .001 ? .1 : 0));
            }
            // Checked, sealed circuits open even while cold or off.
            CaptureIsolation(network, endpoints, ThermalLoops.OpenValves(state));
            int active = state.ConnectedLoops;
            if (rebuilt && active > 0) state.LoopTrip = false;
            state.DutyTrains = active;
            state.Efficiency = availableHeatMW > 0 ? state.SupportedMW / availableHeatMW : 0;
            source.CheckLoopSafety();
            if (!state.Faulted)
                state.Diagnostic = active == 0
                    ? (state.LoopTrip ? "Startup blocked / " : "0/4 circuits ready / ") + state.Loops[0].Diagnostic
                    : active + "/4 circuits ready / " + (active * 25) + "% maximum reactor allocation";
        }

        private static void MigrateMachineHeat(ThermalBlock machine, ThermalLoopState loop)
        {
            loop.ExcessMJ += machine.Store.HotMJ + machine.Store.WasteMJ;
            machine.Store.HotMJ = machine.Store.WasteMJ = 0;
        }
    }
}
