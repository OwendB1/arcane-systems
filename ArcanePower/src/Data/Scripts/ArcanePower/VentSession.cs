using System;
using System.Collections.Generic;
using System.Text;
using ProtoBuf;
using Sandbox.ModAPI;
using Sandbox.ModAPI.Interfaces.Terminal;
using VRage.Game.Components;
using VRage.Utils;

namespace ArcanePower
{
    public enum VentCommand { Sync, Start, Stop, TestShields, SecurityOn, SecurityOff, Standalone, Brayton }

    [ProtoContract]
    public sealed class VentPacket
    {
        [ProtoMember(1)] public long EntityId;
        [ProtoMember(2)] public VentCommand Command;
        [ProtoMember(3)] public MotionState State;
    }

    [MySessionComponentDescriptor(MyUpdateOrder.NoUpdate)]
    public sealed class VentSession : MySessionComponentBase
    {
        private const ushort Channel = 49371;
        private static readonly Dictionary<long, Reactor> Reactors = new Dictionary<long, Reactor>();
        private static readonly Dictionary<long, List<Reactor>> reactorsByGrid = new Dictionary<long, List<Reactor>>();
        internal static List<Reactor> OnGrid(long gridId)
        {
            List<Reactor> local;
            return reactorsByGrid.TryGetValue(gridId, out local) ? local : null;
        }

        internal static void Move(Reactor reactor, VRage.Game.ModAPI.IMyCubeGrid from, VRage.Game.ModAPI.IMyCubeGrid to)
        {
            reactor.InvalidateVentRoute();
            if (from != null)
            {
                var old = OnGrid(from.EntityId);
                if (old != null && old.Remove(reactor) && old.Count == 0)
                {
                    from.OnBlockAdded -= VentBlockChanged;
                    from.OnBlockRemoved -= VentBlockChanged;
                    reactorsByGrid.Remove(from.EntityId);
                }
            }
            if (to == null) return;
            var local = OnGrid(to.EntityId);
            if (local == null)
            {
                reactorsByGrid[to.EntityId] = local = new List<Reactor>();
                to.OnBlockAdded += VentBlockChanged;
                to.OnBlockRemoved += VentBlockChanged;
            }
            local.Add(reactor);
        }

        private static void VentBlockChanged(VRage.Game.ModAPI.IMySlimBlock slim)
        {
            string subtype = slim.BlockDefinition.Id.SubtypeName;
            if (subtype != "ArcanePower_VentDuct" && subtype != "ArcanePower_VentOutlet") return;
            var reactors = OnGrid(slim.CubeGrid.EntityId);
            if (reactors != null) foreach (var reactor in reactors) reactor.InvalidateVentRoute();
        }

        private static bool ready;
        private readonly List<IMyTerminalAction> actions = new List<IMyTerminalAction>();
        private IMyTerminalControlButton control;
        private IMyTerminalControlButton shieldTest;
        private IMyTerminalControlOnOffSwitch security;
        private IMyTerminalControlOnOffSwitch thermalMode;

        public override void BeforeStart()
        {
            MyAPIGateway.Multiplayer.RegisterSecureMessageHandler(Channel, Receive);
            control = MyAPIGateway.TerminalControls.CreateControl<IMyTerminalControlButton, IMyReactor>("ArcanePower_Venting");
            control.Title = MyStringId.GetOrCompute("Vent reactor");
            control.Tooltip = MyStringId.GetOrCompute("Eject the core and shut down. Requires an intact vent route; reserve power can drive ejection with failed controllers.");
            control.SupportsMultipleBlocks = true;
            control.Enabled = b => { Reactor r; return Reactors.TryGetValue(b.EntityId, out r) && r.CanStartVent; };
            control.Action = b => SendCommand(b.EntityId, VentCommand.Start);
            shieldTest = MyAPIGateway.TerminalControls.CreateControl<IMyTerminalControlButton, IMyReactor>("ArcanePower_TestVentShields");
            shieldTest.Title = MyStringId.GetOrCompute("Test vent shields");
            shieldTest.Tooltip = MyStringId.GetOrCompute("Dry run: lower and retract the shields without opening the hatch or ejecting the core. Requires working controllers and containment power.");
            shieldTest.SupportsMultipleBlocks = true;
            shieldTest.Enabled = b => { Reactor r; return Reactors.TryGetValue(b.EntityId, out r) && r.CanTestVentShields; };
            shieldTest.Action = b => SendCommand(b.EntityId, VentCommand.TestShields);
            security = MyAPIGateway.TerminalControls.CreateControl<IMyTerminalControlOnOffSwitch, IMyReactor>("ArcanePower_SecurityMode");
            security.Title = MyStringId.GetOrCompute("Security mode");
            security.Tooltip = MyStringId.GetOrCompute("On: stop if the vent route fails. Off: warn and keep running.");
            security.OnText = MyStringId.GetOrCompute("On");
            security.OffText = MyStringId.GetOrCompute("Off");
            security.SupportsMultipleBlocks = true;
            security.Getter = b => { Reactor r; return Reactors.TryGetValue(b.EntityId, out r) && r.Motion.SecurityMode; };
            security.Setter = (b, enabled) => SendCommand(b.EntityId, enabled ? VentCommand.SecurityOn : VentCommand.SecurityOff);
            thermalMode = MyAPIGateway.TerminalControls.CreateControl<IMyTerminalControlOnOffSwitch, IMyReactor>("ArcanePower_ThermalMode");
            thermalMode.Title = MyStringId.GetOrCompute("Brayton mode");
            thermalMode.Tooltip = MyStringId.GetOrCompute("On: Brayton. Off: standalone. Needs an advanced controller; stops and cools before switching.");
            thermalMode.OnText = MyStringId.GetOrCompute("On");
            thermalMode.OffText = MyStringId.GetOrCompute("Off");
            // A lost controller must not prevent requesting safe retraction.
            // Entering Brayton is independently checked again by the server.
            thermalMode.Enabled = b => { Reactor r; return Reactors.TryGetValue(b.EntityId, out r) && r.ThermalInitialized
                && (r.HasAdvancedController() || r.Motion.Thermal.Requested == ThermalMode.Brayton); };
            thermalMode.Getter = b => { Reactor r; return Reactors.TryGetValue(b.EntityId, out r) && r.Motion.Thermal != null && r.Motion.Thermal.Requested == ThermalMode.Brayton; };
            thermalMode.Setter = (b, enabled) => SendCommand(b.EntityId, enabled ? VentCommand.Brayton : VentCommand.Standalone);
            AddAction("ArcanePower_StartVent", "Vent reactor", VentCommand.Start);
            AddAction("ArcanePower_TestVentShields", "Test vent shields", VentCommand.TestShields);
            MyAPIGateway.TerminalControls.CustomControlGetter += Controls;
            MyAPIGateway.TerminalControls.CustomActionGetter += Actions;
            ready = true;
            if (!MyAPIGateway.Multiplayer.IsServer)
                foreach (var r in Reactors.Values) SendCommand(r.Id, VentCommand.Sync);
        }

        private void AddAction(string id, string title, VentCommand command)
        {
            var action = MyAPIGateway.TerminalControls.CreateAction<IMyReactor>(id);
            action.Name = new StringBuilder(title);
            action.Icon = @"Textures\GUI\Icons\Actions\Toggle.dds";
            action.ValidForGroups = true;
            action.Enabled = b => { Reactor r; return Reactors.TryGetValue(b.EntityId, out r)
                && (command == VentCommand.TestShields ? r.CanTestVentShields
                    : r.CanStartVent); };
            action.Action = b => SendCommand(b.EntityId, command, true);
            action.Writer = (b, text) => { Reactor r; if (Reactors.TryGetValue(b.EntityId, out r))
                text.Append(command == VentCommand.TestShields ? r.Motion.ShieldTest.ToString()
                    : r.Motion.VentReady ? r.Motion.Vent.ToString() : "Route required"); };
            actions.Add(action);
        }

        private void Controls(IMyTerminalBlock block, List<IMyTerminalControl> list)
        {
            if (Reactors.ContainsKey(block.EntityId)) { list.Add(control); list.Add(shieldTest); list.Add(security); }
            Reactor r;
            if (Reactors.TryGetValue(block.EntityId, out r) && r.ThermalVariant) list.Add(thermalMode);
        }
        private void Actions(IMyTerminalBlock block, List<IMyTerminalAction> list)
        {
            if (Reactors.ContainsKey(block.EntityId)) list.AddRange(actions);
        }

        internal static IEnumerable<Reactor> All { get { return Reactors.Values; } }
        internal static int Count { get { return Reactors.Count; } }
        internal static Reactor Find(long id) { Reactor result; return Reactors.TryGetValue(id, out result) ? result : null; }

        internal static void Add(Reactor reactor)
        {
            Reactors[reactor.Id] = reactor;
            Move(reactor, null, reactor.Block.CubeGrid);
            reactor.Block.CubeGridChanged += reactor.GridChanged;
            if (ready && !MyAPIGateway.Multiplayer.IsServer) SendCommand(reactor.Id, VentCommand.Sync);
        }
        internal static void Remove(Reactor reactor)
        {
            reactor.ReleaseConveyors();
            reactor.Block.CubeGridChanged -= reactor.GridChanged;
            Move(reactor, reactor.Block.CubeGrid, null);
            Reactors.Remove(reactor.Id);
        }

        internal static void SendCommand(long entityId, VentCommand command, bool nativeAction = false)
        {
            if (!ready) return;
            if (MyAPIGateway.Multiplayer.IsServer)
            {
                Reactor r;
                if (!Reactors.TryGetValue(entityId, out r)) return;
                // SE authorizes native toolbar/timer/PB actions. A listen host
                // still has Session.Player while another owner's timer runs.
                // The trusted flag is local only; remote packets always use sender identity.
                var player = MyAPIGateway.Session.Player;
                if (!nativeAction && player != null && !r.Block.HasPlayerAccess(player.IdentityId)) return;
                Apply(r, command);
            }
            else PowerNetwork.Send(Channel, new VentPacket { EntityId = entityId, Command = command }, 0);
        }

        private static void Apply(Reactor reactor, VentCommand command)
        {
            if (command == VentCommand.Start) reactor.RequestVent(true);
            else if (command == VentCommand.Stop) reactor.RequestVent(false);
            else if (command == VentCommand.TestShields) reactor.RequestVentShieldTest();
            else if (command == VentCommand.SecurityOn) reactor.SetSecurityMode(true);
            else if (command == VentCommand.SecurityOff) reactor.SetSecurityMode(false);
            else if (command == VentCommand.Standalone) reactor.RequestThermalMode(ThermalMode.Standalone);
            else if (command == VentCommand.Brayton) reactor.RequestThermalMode(ThermalMode.Brayton);
        }

        private void Receive(ushort channel, byte[] bytes, ulong sender, bool fromServer)
        {
            if (bytes == null || bytes.Length == 0 || bytes.Length > PowerNetwork.MaxPacketBytes) return;
            try
            {
                var packet = MyAPIGateway.Utilities.SerializeFromBinary<VentPacket>(bytes);
                if (packet == null) return;
                PowerNetwork.OnGameThread(() =>
                {
                    if (!ready) return;
                    Reactor r;
                    if (!Reactors.TryGetValue(packet.EntityId, out r)) return;
                    if (MyAPIGateway.Multiplayer.IsServer)
                    {
                        if (fromServer || packet.State != null || packet.Command < VentCommand.Sync || packet.Command > VentCommand.Brayton) return;
                        if (packet.Command == VentCommand.Sync)
                        {
                            if (!PowerNetwork.CanRequest(Channel, sender, r.Id) || !PowerNetwork.Observe(sender, r.Entity)) return;
                            PowerNetwork.Send(Channel, Snapshot(r), sender);
                            return;
                        }
                        long identity = MyAPIGateway.Players.TryGetIdentityId(sender);
                        if (identity == 0 || !r.Block.HasPlayerAccess(identity)) return;
                        if (!PowerNetwork.CanRequest(Channel, sender, r.Id, true)) return;
                        PowerNetwork.Observe(sender, r.Entity);
                        Apply(r, packet.Command);
                    }
                    else if (fromServer && packet.State != null && packet.State.EntityId == packet.EntityId)
                        r.ReceiveState(packet.State);
                });
            }
            catch (Exception error) { MyLog.Default.WriteLine("ArcanePower: ignored invalid vent packet: " + error.Message); }
        }

        private static VentPacket Snapshot(Reactor reactor)
        {
            return new VentPacket { EntityId = reactor.Id, State = reactor.Snapshot() };
        }

        internal static void Broadcast(Reactor reactor)
        {
            if (ready && MyAPIGateway.Multiplayer.IsServer)
                PowerNetwork.Broadcast(Channel, reactor.Entity, reactor, r => Snapshot(r));
        }

        public override VRage.Game.MyObjectBuilder_SessionComponent GetObjectBuilder()
        {
            // SE snapshots the checkpoint before grids, but calls SaveData after
            // both. Flush registered block storage here so it enters this save.
            SaveData();
            return base.GetObjectBuilder();
        }

        public override void SaveData()
        {
            foreach (var r in Reactors.Values) r.SaveMotion();
        }

        protected override void UnloadData()
        {
            if (ready)
            {
                MyAPIGateway.Multiplayer.UnregisterSecureMessageHandler(Channel, Receive);
                MyAPIGateway.TerminalControls.CustomControlGetter -= Controls;
                MyAPIGateway.TerminalControls.CustomActionGetter -= Actions;
            }
            ready = false;
            foreach (var reactor in Reactors.Values)
            {
                reactor.ReleaseConveyors();
                reactor.Block.CubeGridChanged -= reactor.GridChanged;
                Move(reactor, reactor.Block.CubeGrid, null);
            }
            Reactors.Clear();
            reactorsByGrid.Clear();
            actions.Clear();
        }
    }
}
