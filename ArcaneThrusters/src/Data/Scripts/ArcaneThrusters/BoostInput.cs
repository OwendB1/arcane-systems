using System.Collections.Generic;
using ProtoBuf;
using Sandbox.ModAPI;
using VRage.Game.Components;
using VRage.Game.ModAPI;
using VRage.ModAPI;

namespace ArcaneThrusters
{
    [ProtoContract]
    public sealed class BoostHold
    {
        [ProtoMember(1)] public long Controller;
        [ProtoMember(2)] public bool Held;
    }

    // Keyboard flight fires engines at 0 or 100%, so throttle cannot request boost.
    // The pilot holds a boost input to spend plasma: the game's Sprint control
    // (Shift by default; ship controllers ignore it), a recorded key, or a recorded
    // gamepad button or trigger (BoostBinding). Clients report the hold; the server
    // validates the pilot and expires holds that stop refreshing.
    [MySessionComponentDescriptor(MyUpdateOrder.AfterSimulation)]
    public sealed class BoostInput : MySessionComponentBase
    {
        private const ushort Channel = 49763;
        private const int KeepAliveFrames = 20, ExpiryFrames = 60;
        private static readonly Dictionary<long, int> Held = new Dictionary<long, int>();
        private static readonly List<long> Stale = new List<long>();
        private static readonly List<IMyPlayer> Players = new List<IMyPlayer>();
        private long sentController;
        private bool sentHeld, registered, chat;
        private int sentAt;

        public override void LoadData()
        {
            if (MyAPIGateway.Utilities.IsDedicated) return;
            BoostBinding.Load();
            MyAPIGateway.Utilities.MessageEntered += BoostBinding.Chat;
            chat = true;
        }

        public override void BeforeStart()
        {
            if (!MyAPIGateway.Multiplayer.IsServer) return;
            MyAPIGateway.Multiplayer.RegisterSecureMessageHandler(Channel, Receive);
            registered = true;
        }

        public override void UpdateAfterSimulation()
        {
            if (MyAPIGateway.Utilities.IsDedicated || MyAPIGateway.Session == null) return;
            var controller = MyAPIGateway.Session.ControlledObject as IMyShipController;
            bool piloting = controller != null && !controller.MarkedForClose && controller.ControlThrusters;
            bool menus = MyAPIGateway.Gui.IsCursorVisible || MyAPIGateway.Gui.ChatEntryVisible;
            BoostBinding.Update(piloting && !menus);
            bool held = piloting && !menus && BoostBinding.IsHeld();
            long id = held ? controller.EntityId : 0;
            int frame = MyAPIGateway.Session.GameplayFrameCounter;
            if (held == sentHeld && id == sentController && (!held || frame - sentAt < KeepAliveFrames)) return;
            if (sentHeld && sentController != id) Submit(sentController, false);
            if (held) Submit(id, true);
            sentHeld = held;
            sentController = id;
            sentAt = frame;
        }

        private static void Submit(long controller, bool held)
        {
            if (MyAPIGateway.Multiplayer.IsServer) { Apply(controller, held); return; }
            var data = MyAPIGateway.Utilities.SerializeToBinary(new BoostHold { Controller = controller, Held = held });
            MyAPIGateway.Multiplayer.SendMessageToServer(Channel, data, true);
        }

        private static void Receive(ushort channel, byte[] data, ulong sender, bool fromServer)
        {
            if (!MyAPIGateway.Multiplayer.IsServer || data == null || data.Length > 64) return;
            BoostHold hold;
            try { hold = MyAPIGateway.Utilities.SerializeFromBinary<BoostHold>(data); }
            catch { return; }
            if (hold == null) return;
            if (!hold.Held) { Held.Remove(hold.Controller); return; }
            IMyEntity entity;
            var controller = MyAPIGateway.Entities.TryGetEntityById(hold.Controller, out entity) ? entity as IMyShipController : null;
            if (controller == null || controller.ControllerInfo == null) return;
            Players.Clear();
            MyAPIGateway.Players.GetPlayers(Players, p => p.SteamUserId == sender);
            if (Players.Count == 1 && controller.ControllerInfo.ControllingIdentityId == Players[0].IdentityId)
                Apply(hold.Controller, true);
            Players.Clear();
        }

        private static void Apply(long controller, bool held)
        {
            if (held) Held[controller] = MyAPIGateway.Session.GameplayFrameCounter + ExpiryFrames;
            else Held.Remove(controller);
        }

        // Server: does a pilot of this construct currently hold boost?
        internal static bool Active(IMyCubeGrid grid)
        {
            if (Held.Count == 0 || grid == null) return false;
            int frame = MyAPIGateway.Session.GameplayFrameCounter;
            bool active = false;
            foreach (var pair in Held)
            {
                IMyEntity entity;
                var controller = pair.Value >= frame && MyAPIGateway.Entities.TryGetEntityById(pair.Key, out entity)
                    ? entity as IMyShipController : null;
                if (controller == null || controller.MarkedForClose) { Stale.Add(pair.Key); continue; }
                if (controller.CubeGrid == grid || controller.CubeGrid.IsSameConstructAs(grid)) { active = true; break; }
            }
            foreach (long id in Stale) Held.Remove(id);
            Stale.Clear();
            return active;
        }

        protected override void UnloadData()
        {
            if (registered) MyAPIGateway.Multiplayer.UnregisterSecureMessageHandler(Channel, Receive);
            if (chat) MyAPIGateway.Utilities.MessageEntered -= BoostBinding.Chat;
            Held.Clear();
        }
    }
}
