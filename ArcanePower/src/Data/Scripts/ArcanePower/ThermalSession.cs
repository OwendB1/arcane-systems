using System;
using System.Collections.Generic;
using Sandbox.ModAPI;
using ProtoBuf;
using VRage.Game.Components;

namespace ArcanePower
{
    [ProtoContract]
    public sealed class ThermalRotorPacket
    {
        [ProtoMember(1)] public long EntityId;
        [ProtoMember(2)] public ThermalRotorState State;
        [ProtoMember(3)] public ThermalRadiatorState Radiator;
        [ProtoMember(4)] public ThermalCoolingState Cooling;
    }

    [MySessionComponentDescriptor(MyUpdateOrder.AfterSimulation)]
    public sealed partial class ThermalSession : MySessionComponentBase
    {
        private static readonly Dictionary<long, ThermalBlock> Blocks = new Dictionary<long, ThermalBlock>();
        private static readonly Dictionary<long, ThermalCircuitCache> circuitGraphs = new Dictionary<long, ThermalCircuitCache>();
        private int tick;
        private const ushort RotorChannel = 49375;
        private static bool ready;
        private readonly Dictionary<long, int> replicaTicks = new Dictionary<long, int>();
        private readonly Dictionary<long, long> replicaSequences = new Dictionary<long, long>();
        // Plant scratch state, reused every server frame. Machines stay sorted by
        // entity id. Registration, removal and grid changes invalidate the index.
        private static readonly List<ThermalBlock> activeMachines = new List<ThermalBlock>();
        private static bool machinesChanged = true;
        private readonly Dictionary<long, List<ThermalBlock>> machinesByGrid = new Dictionary<long, List<ThermalBlock>>();
        private readonly List<List<ThermalBlock>> gridListPool = new List<List<ThermalBlock>>();
        private readonly List<Reactor> sources = new List<Reactor>();
        private readonly HashSet<long> claimed = new HashSet<long>();
        private readonly List<ThermalBlock> attachedScratch = new List<ThermalBlock>();
        private static readonly MachineOrder ById = new MachineOrder();
        private sealed class MachineOrder : IComparer<ThermalBlock>
        { public int Compare(ThermalBlock a, ThermalBlock b) { return a.Entity.EntityId.CompareTo(b.Entity.EntityId); } }
        internal static string Census()
        {
            int pipes = 0, trains = 0, cooling = 0;
            foreach (var block in Blocks.Values)
                if (block.Spec.Kind == ThermalKind.Pipe) pipes++;
                else if (block.Spec.Kind == ThermalKind.Train) trains++;
                else if (block.IsCooling) cooling++;
            return "Thermal blocks " + Blocks.Count + " (pipes " + pipes + ", turbines " + trains + ", cooling " + cooling + ")";
        }
        internal static void Add(ThermalBlock block)
        {
            Blocks[block.Entity.EntityId] = block;
            block.Block.CubeGridChanged += MachineGridChanged;
            machinesChanged = true;
            InvalidateCircuits(block.Block.CubeGrid.EntityId);
            if (ready && !MyAPIGateway.Multiplayer.IsServer && HasTelemetry(block)) RequestRotor(block);
        }
        internal static void Remove(ThermalBlock block)
        {
            if (MyAPIGateway.Session != null && MyAPIGateway.Multiplayer.IsServer)
            { block.AccountOutput(); block.OutputGrant = null; block.SetOutput(0); }
            block.Block.CubeGridChanged -= MachineGridChanged;
            Blocks.Remove(block.Block.EntityId);
            machinesChanged = true;
            if (block.Block.CubeGrid != null) InvalidateCircuits(block.Block.CubeGrid.EntityId);
        }
        internal static void Remove(Reactor source)
        {
            if (MyAPIGateway.Session != null && MyAPIGateway.Multiplayer.IsServer && source.Motion != null && source.Motion.Thermal != null)
            {
                if (source.ThermalInitialized) source.AccountThermalOutput();
                foreach (var block in Blocks.Values)
                    if (block.OutputGrant != null && block.OutputGrant.Source == source.Motion.Thermal)
                    { block.AccountOutput(); block.OutputGrant = null; block.SetOutput(0); }
            }
            circuitGraphs.Remove(source.Id);
        }

        private static void MachineGridChanged(VRage.Game.ModAPI.IMyCubeGrid oldGrid)
        {
            machinesChanged = true;
        }

        private static void InvalidateCircuits(long gridId)
        {
            foreach (var entry in circuitGraphs)
                if (entry.Value.Nodes.Exists(node => node.GridId == gridId)) entry.Value.Invalidated = true;
        }

        public override void BeforeStart()
        {
            MyAPIGateway.Multiplayer.RegisterSecureMessageHandler(RotorChannel, ReceiveRotor);
            if (MyAPIGateway.Multiplayer.IsServer) MyAPIGateway.Utilities.RegisterMessageHandler(PropulsionChannel, RegisterPropulsion);
            InitializeFlow();
            ready = true;
            if (!MyAPIGateway.Multiplayer.IsServer)
                foreach (var block in Blocks.Values) if (HasTelemetry(block)) RequestRotor(block);
        }

        private static bool HasTelemetry(ThermalBlock block)
        { return block.Spec.Kind == ThermalKind.Train || block.IsCooling; }

        private static ThermalRotorPacket MotionPacket(ThermalBlock block)
        { return new ThermalRotorPacket { EntityId = block.Entity.EntityId, State = block.Store.Rotor,
            Radiator = block.Store.Radiator, Cooling = block.CaptureCooling() }; }

        private static void RequestRotor(ThermalBlock block)
        {
            PowerNetwork.Send(RotorChannel, new ThermalRotorPacket { EntityId = block.Entity.EntityId }, 0);
        }

        private void ReceiveRotor(ushort channel, byte[] bytes, ulong sender, bool fromServer)
        {
            if (bytes == null || bytes.Length == 0 || bytes.Length > PowerNetwork.MaxPacketBytes) return;
            try
            {
                var packet = MyAPIGateway.Utilities.SerializeFromBinary<ThermalRotorPacket>(bytes);
                if (packet == null) return;
                PowerNetwork.OnGameThread(() =>
                {
                    ThermalBlock block;
                    if (!ready || !Blocks.TryGetValue(packet.EntityId, out block) || !HasTelemetry(block)) return;
                    if (MyAPIGateway.Multiplayer.IsServer)
                    {
                        // Clients may ask for a read-only pose; they can never
                        // submit drive, pressure, inventory or speed state.
                        if (fromServer || packet.State != null || packet.Radiator != null || packet.Cooling != null) return;
                        if (PowerNetwork.CanRequest(RotorChannel, sender, block.Entity.EntityId) && PowerNetwork.Observe(sender, block.Entity))
                            PowerNetwork.Send(RotorChannel, MotionPacket(block), sender);
                    }
                    else if (fromServer)
                    {
                        long id = block.Entity.EntityId, previous;
                        if (packet.State != null && !packet.State.Valid(id) || packet.Radiator != null && !packet.Radiator.Valid(id)
                            || packet.Cooling != null && !packet.Cooling.Valid(id)) return;
                        if (block.Spec.Kind == ThermalKind.Train ? packet.State == null : packet.Cooling == null) return;
                        long sequence = packet.State == null ? packet.Cooling.Sequence : packet.State.Sequence;
                        if (replicaSequences.TryGetValue(id, out previous) && sequence <= previous) return;
                        replicaSequences[id] = sequence; replicaTicks[id] = tick;
                        block.ReceiveRotor(packet.State); block.ReceiveRadiator(packet.Radiator); block.ReceiveCooling(packet.Cooling);
                    }
                });
            }
            catch (Exception error) { VRage.Utils.MyLog.Default.WriteLine("ArcanePower: ignored invalid rotor packet: " + error.Message); }
        }

        public override void UpdateAfterSimulation()
        {
            if (MyAPIGateway.Session == null) return;
            long profiled = ArcaneProfiler.Start();
            bool server = MyAPIGateway.Multiplayer.IsServer;
            BeginFlowFrame();
            long plantProfiled = ArcaneProfiler.Start();
            try
            {
                IndexMachines(server);
                if (server) { LinkRadiators(); AdvancePlant(); }
            }
            catch (Exception error)
            {
                VRage.Utils.MyLog.Default.WriteLine("ArcanePower: thermal runtime isolated after fault: " + error);
                // Keep outstanding grants to settle the last native interval.
                // Discarding them would falsely fault every turbine next tick.
                if (server)
                {
                    foreach (var block in Blocks.Values) { block.SetOutput(0); block.RotorLoad = 0; block.CoolingRejectedMW = 0; }
                    foreach (var source in VentSession.All) if (source.ThermalVariant) source.FailThermalRuntime();
                }
            }
            ArcaneProfiler.Stop(ProfileSection.ThermalPlant, plantProfiled);
            long machinesProfiled = ArcaneProfiler.Start();
            foreach (var block in activeMachines)
                if (block.Spec.Kind == ThermalKind.Radiator) block.AdvanceRadiator();
            foreach (var block in activeMachines)
            {
                if (!server)
                {
                    int updated;
                    bool stale = !replicaTicks.TryGetValue(block.Entity.EntityId, out updated) || tick - updated > 180;
                    if (stale) block.ExpireTelemetry();
                    if (tick % 120 == 0 && (stale || PowerNetwork.NeedsRemoteRefresh(block.Entity))) RequestRotor(block);
                }
                block.AdvanceRotor();
                if (block.Spec.Kind != ThermalKind.Radiator) block.AdvanceRadiator();
                if (server && ready && tick % 30 == (block.Entity.EntityId & 0x7fff) % 30)
                {
                    PowerNetwork.Broadcast(RotorChannel, block.Entity, block, b => MotionPacket(b));
                    if (block.IsCooling) TerminalInfo.Refresh(block.Block, ref block.InfoRefreshedAt);
                }
            }
            ArcaneProfiler.Stop(ProfileSection.ThermalMachines, machinesProfiled);
            long flowProfiled = ArcaneProfiler.Start();
            UpdateFlow();
            ArcaneProfiler.Stop(ProfileSection.ThermalFlow, flowProfiled);
            // Block storage is written when SE serializes each block (save,
            // streaming, blueprint), not on a timer; see ThermalBlock.IsSerialized.
            // Composite logic (another mod on the block) skips IsSerialized.
            if (server && tick % 300 == 0)
                foreach (var block in Blocks.Values) if (block.Entity != null && block.Entity.GameLogic != block) block.Save();
            ++tick;
            ArcaneProfiler.Stop(ProfileSection.ThermalSession, profiled);
        }

        private void IndexMachines(bool server)
        {
            if (!machinesChanged) return;
            activeMachines.Clear();
            foreach (var list in machinesByGrid.Values) { list.Clear(); gridListPool.Add(list); }
            machinesByGrid.Clear();
            foreach (var machine in Blocks.Values)
            {
                // Pipes participate in topology only. Turbines and cooling blocks
                // own the per-frame accounting, motion and telemetry work.
                if (HasTelemetry(machine)) activeMachines.Add(machine);
                if (!server) continue;
                var grid = machine.Block.CubeGrid;
                if (grid == null) continue;
                List<ThermalBlock> list;
                if (!machinesByGrid.TryGetValue(grid.EntityId, out list))
                {
                    if (gridListPool.Count > 0) { list = gridListPool[gridListPool.Count - 1]; gridListPool.RemoveAt(gridListPool.Count - 1); }
                    else list = new List<ThermalBlock>();
                    machinesByGrid[grid.EntityId] = list;
                }
                list.Add(machine);
            }
            activeMachines.Sort(ById);
            foreach (var list in machinesByGrid.Values) list.Sort(ById);
            machinesChanged = false;
        }

        private void AdvancePlant()
        {
            rotarySnapshots.Clear();
            sources.Clear();
            foreach (var reactor in VentSession.All)
                if (reactor.ThermalInitialized) { sources.Add(reactor); reactor.BeginThermalFrame(); }
            sources.Sort((a, b) => a.Id.CompareTo(b.Id));
            // Settle last interval against its original source/circuit BEFORE
            // topology changes. A split, shutdown or repair cannot skip payment.
            foreach (var machine in activeMachines)
            {
                machine.AccountOutput();
                machine.OutputGrantMW = 0;
                machine.RotorLoad = 0; machine.RotorHotC = 45;
                machine.CoolingRejectedMW = 0;
                machine.CoolingConnected = false; machine.CoolingPowered = true;
            }
            claimed.Clear();
            foreach (var source in sources)
            {
                source.AccountThermalOutput();
                var state = source.Motion.Thermal;
                if (state.Mode == ThermalMode.Standalone)
                {
                    foreach (var loop in state.Loops) loop.Connected = false;
                    state.Efficiency = ThermalMath.StandaloneEfficiency;
                    state.CoolingMW = source.ThermalHeatMW * (1 - ThermalMath.StandaloneEfficiency);
                    state.RejectedMW = ThermalMath.Reject(state.Store, state.CoolingMW / 60, false) * 60;
                    if (!source.ThermalCanRun)
                        state.RejectedMW += ThermalMath.Reject(state.Store,
                            Math.Max(0, state.CoolingMW - state.RejectedMW) / 60, true) * 60;
                    state.Diagnostic = "Standalone / integrated cooling";
                    if (state.Settled && source.ThermalCanRun) state.SupportedMW = source.ThermalHeatMW * ThermalMath.StandaloneEfficiency;
                    source.GrantStandaloneOutput();
                    CaptureInternalFlow(source);
                }
                else
                {
                    long circuitsProfiled = ArcaneProfiler.Start();
                    AdvanceLoops(source, claimed);
                    ArcaneProfiler.Stop(ProfileSection.ThermalCircuits, circuitsProfiled);
                    if (!source.ThermalCanRun) CoolHousing(source);
                }
                ThermalCircuitCache assembly;
                circuitGraphs.TryGetValue(source.Id, out assembly);
                // Same membership as testing every machine: claimed by this source,
                // and on the housing's grid or in its Brayton assembly. Summed in
                // entity-id order, like the full scan.
                attachedScratch.Clear();
                List<ThermalBlock> local;
                if (machinesByGrid.TryGetValue(source.Block.CubeGrid.EntityId, out local))
                    foreach (var machine in local)
                        if (machine.SourceId == source.Id) attachedScratch.Add(machine);
                if (state.Mode == ThermalMode.Brayton && assembly != null)
                {
                    foreach (var node in assembly.Nodes)
                    {
                        ThermalBlock machine;
                        if (Blocks.TryGetValue(node.Id, out machine) && machine.SourceId == source.Id
                            && machine.Block.CubeGrid != source.Block.CubeGrid) attachedScratch.Add(machine);
                    }
                    attachedScratch.Sort(ById);
                }
                foreach (var machine in attachedScratch)
                    state.AttachedHeatMJ += machine.Store.HotMJ + machine.Store.WasteMJ;
                if (!state.Settled) state.Diagnostic = source.ThermalModeTransitionHint;
                // Forecast only a completed interval: settled production and
                // current circuit cooling/topology must describe the same frame.
                source.UpdateThermalForecast();
            }
            foreach (var machine in activeMachines)
            {
                // Unattached old radiator inventories can still radiate locally.
                // New operation stores no heat in machinery or pipe blocks.
                if ((machine.Spec.Kind == ThermalKind.Radiator || machine.Spec.Kind == ThermalKind.HullRadiator)
                    && (machine.Store.HotMJ > 0 || machine.Store.WasteMJ > 0)
                    && !claimed.Contains(machine.Entity.EntityId) && machine.Healthy)
                {
                    double capacity = machine.Unit().CoolingMW / 60;
                    double rejected = ThermalMath.Reject(machine.Store, capacity, false);
                    rejected += ThermalMath.Reject(machine.Store, capacity - rejected, true);
                    machine.CoolingRejectedMW = rejected * 60;
                }
                if (machine.Generator != null) machine.SetOutput(machine.Healthy ? machine.OutputGrantMW : 0);
            }
        }

        private static void CoolHousing(Reactor source)
        {
            var state = source.Motion.Thermal;
            double budget = source.ThermalHeatMW * .02 / 60;
            double rejected = ThermalMath.Reject(state.Store, budget, false);
            rejected += ThermalMath.Reject(state.Store, budget - rejected, true);
            foreach (var loop in state.Loops)
            {
                double amount = Math.Min(loop.ExcessMJ, Math.Max(0, budget - rejected));
                loop.ExcessMJ -= amount; loop.RejectedMW += amount * 60; rejected += amount;
            }
            state.RejectedMW += rejected * 60;
        }

        public override VRage.Game.MyObjectBuilder_SessionComponent GetObjectBuilder() { SaveData(); return base.GetObjectBuilder(); }
        public override void SaveData() { foreach (var block in Blocks.Values) block.Save(); }
        protected override void UnloadData()
        {
            if (ready) MyAPIGateway.Multiplayer.UnregisterSecureMessageHandler(RotorChannel, ReceiveRotor);
            if (ready && MyAPIGateway.Multiplayer.IsServer) MyAPIGateway.Utilities.UnregisterMessageHandler(PropulsionChannel, RegisterPropulsion);
            propulsion.Clear();
            UnloadFlow();
            ThermalPipeJoint.Unload();
            ready = false;
            foreach (var block in Blocks.Values) block.Block.CubeGridChanged -= MachineGridChanged;
            Blocks.Clear(); circuitGraphs.Clear();
            activeMachines.Clear(); machinesChanged = true;
            replicaTicks.Clear(); replicaSequences.Clear();
        }
    }
}
