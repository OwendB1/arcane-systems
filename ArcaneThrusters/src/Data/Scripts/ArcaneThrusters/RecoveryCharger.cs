using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.Common.ObjectBuilders;
using Sandbox.Definitions;
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI;
using VRage;
using VRage.Game;
using VRage.Game.Components;
using VRage.ModAPI;
using VRage.ObjectBuilders;

namespace ArcaneThrusters
{
    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_OxygenTank), false, "ArcaneThrusters_RecoveryChargerLG")]
    public sealed class RecoveryCharger : MyGameLogicComponent
    {
        internal const long HeatChannel = 0x41524350524f5001L;
        internal static readonly MyDefinitionId Plasma = MyDefinitionId.Parse("GasProperties/ArcaneThrusters_HydrogenPlasma");
        private const double HeatPerLitre = PropulsionRates.PlasmaHeatMJPerLitre, PowerPerLitre = .02;
        // 1 GW of circuit heat and 20 MW of ionizer power make 1,000 L/s.
        private const float MaxMW = 20;
        private static readonly MyDefinitionId Hydrogen = MyDefinitionId.Parse("GasProperties/Hydrogen");
        private readonly List<IMyGasTank> destinations = new List<IMyGasTank>();
        private readonly List<IMyGasTank> sources = new List<IMyGasTank>();
        private readonly List<IMyGasTank> scanned = new List<IMyGasTank>();
        private string state = "Waiting for circuit heat";
        private IMyGasTank feed;
        private MyResourceSinkComponent sink;
        private Func<float> native;
        private float initialMax, wanted;
        private int lastOffer = -1000, nextScan;
        private double produced;
        private FieldReading reading;
        private bool registered;

        public override void Init(MyObjectBuilder_EntityBase builder) { NeedsUpdate = MyEntityUpdateEnum.BEFORE_NEXT_FRAME; }

        public override void UpdateOnceBeforeFrame()
        {
            feed = (IMyGasTank)Entity;
            if (feed.CubeGrid.Physics == null) return;
            if (MyAPIGateway.Session == null || (sink = feed.Components.Get<MyResourceSinkComponent>()) == null)
            { NeedsUpdate |= MyEntityUpdateEnum.BEFORE_NEXT_FRAME; return; }
            feed.AppendingCustomInfo += Info;
            if (!MyAPIGateway.Multiplayer.IsServer) return;
            var power = MyResourceDistributorComponent.ElectricityId;
            initialMax = sink.MaxRequiredInputByType(power);
            native = sink.SetRequiredInputFuncByType(power, Demand);
            sink.SetMaxRequiredInputByType(power, initialMax + MaxMW);
            Register(ConvertHeat);
            registered = true;
            NeedsUpdate |= MyEntityUpdateEnum.EACH_10TH_FRAME | MyEntityUpdateEnum.EACH_100TH_FRAME;
        }

        private void Register(Func<double,double> convert)
        {
            MyAPIGateway.Utilities.SendModMessage(HeatChannel,
                new MyTuple<IMyFunctionalBlock,Func<double,double>>(feed, convert));
        }

        private float Demand() { return native() + (feed.Enabled && feed.IsFunctional ? wanted : 0); }
        public override void UpdateAfterSimulation100() { Register(ConvertHeat); }
        public override void UpdateAfterSimulation10()
        {
            if (MyAPIGateway.Session.GameplayFrameCounter - lastOffer > 1)
            { wanted = 0; produced = 0; state = feed.Enabled ? "Waiting for circuit heat: reactor off or circuit incomplete" : "Off"; }
            sink.Update();
            if (MyAPIGateway.Session.GameplayFrameCounter % 60 < 10)
            {
                var snapshot = new FieldReading { EntityId = feed.EntityId, State = state, Demand = wanted, LitresPerSecond = produced };
                ShowReading(snapshot);
                FieldTelemetry.Send(feed, snapshot);
            }
        }

        private bool Reachable(IMyGasTank t)
        {
            return !t.MarkedForClose && t.IsWorking && t.HasInventory && t.HasPlayerAccess(feed.OwnerId)
                && feed.GetInventory().IsConnectedTo(t.GetInventory());
        }

        // Charging needs no Stockpile anywhere. Hydrogen comes from the charger's own
        // buffer and its own ship's hydrogen tanks, never from docked craft. Plasma goes
        // to every connected plasma tank, docked craft first, so a locked shuttle fills
        // without switching its tank to Stockpile.
        private void Scan()
        {
            destinations.Clear();
            sources.Clear();
            scanned.Clear();
            var terminal = MyAPIGateway.TerminalActionsHelper.GetTerminalSystemForGrid(feed.CubeGrid);
            if (terminal != null) terminal.GetBlocksOfType(scanned, t => t != feed);
            sources.Add(feed);
            foreach (var tank in scanned)
            {
                var gas = (tank.SlimBlock.BlockDefinition as MyGasTankDefinition).StoredGasId;
                if (gas == Plasma) destinations.Add(tank);
                else if (gas == Hydrogen && tank.CubeGrid.IsSameConstructAs(feed.CubeGrid)) sources.Add(tank);
            }
            destinations.Sort((a, b) => Docked(b).CompareTo(Docked(a)));
            scanned.Clear();
        }

        private bool Docked(IMyGasTank tank) { return !tank.CubeGrid.IsSameConstructAs(feed.CubeGrid); }

        private double HydrogenAvailable()
        {
            double total = 0;
            foreach (var tank in sources)
                if (tank == feed || !tank.Stockpile && Reachable(tank)) total += tank.Capacity * tank.FilledRatio;
            return total;
        }

        // Draws hydrogen from the buffer first, then the ship's tanks.
        private double DrawHydrogen(double litres)
        {
            double drawn = 0;
            foreach (var tank in sources)
            {
                if (drawn >= litres) break;
                if (tank != feed && (tank.Stockpile || !Reachable(tank)) || tank.FilledRatio <= 0) continue;
                double before = tank.FilledRatio;
                tank.ChangeFilledRatio(Math.Max(0, before - (litres - drawn) / tank.Capacity), true);
                drawn += Math.Max(0, (before - tank.FilledRatio) * tank.Capacity);
            }
            return drawn;
        }

        private void ReturnHydrogen(double litres)
        {
            foreach (var tank in sources)
            {
                if (litres <= .000001) return;
                double before = tank.FilledRatio;
                tank.ChangeFilledRatio(Math.Min(1, before + litres / tank.Capacity), true);
                litres -= Math.Max(0, (tank.FilledRatio - before) * tank.Capacity);
            }
        }

        private double ConvertHeat(double offeredMJ)
        {
            lastOffer = MyAPIGateway.Session.GameplayFrameCounter;
            wanted = 0;
            produced = 0;
            if (feed.MarkedForClose || !feed.Enabled || !feed.IsFunctional || !feed.HasInventory)
            { state = "Off"; return 0; }
            if (offeredMJ <= 0) { state = "Waiting for circuit heat"; return 0; }
            if (lastOffer >= nextScan)
            {
                Scan();
                nextScan = lastOffer + 60;
            }
            double hydrogen = HydrogenAvailable();
            if (hydrogen <= 0) { state = "No hydrogen on this ship"; return 0; }
            var power = MyResourceDistributorComponent.ElectricityId;
            double delivered = Math.Max(0, sink.CurrentInputByType(power) - native());
            double remaining = Math.Min(offeredMJ / HeatPerLitre, hydrogen);
            double consumed = 0, unallocated = remaining;
            bool room = false;
            foreach (var tank in destinations)
            {
                if (tank.FilledRatio >= 1 || !Reachable(tank)) continue;
                room = true;
                double demand = Math.Min(remaining, (1 - tank.FilledRatio) * tank.Capacity);
                double requested = Math.Min(demand, unallocated);
                wanted = (float)Math.Min(MaxMW, wanted + requested * PowerPerLitre * 60);
                unallocated -= requested;
                double batch = Math.Min(demand, delivered / (60 * PowerPerLitre) - consumed);
                if (batch <= .000001) continue;
                double removed = DrawHydrogen(batch);
                double start = tank.FilledRatio;
                tank.ChangeFilledRatio(Math.Min(1, start + removed / tank.Capacity), true);
                double accepted = Math.Max(0, (tank.FilledRatio - start) * tank.Capacity);
                if (removed > accepted + .000001) ReturnHydrogen(removed - accepted);
                consumed += accepted;
                remaining -= accepted;
                if (remaining <= .000001) break;
            }
            produced = consumed * 60;
            state = !room ? "Plasma storage full or not connected" : consumed > 0 ? "Charging"
                : "Waiting for ionizer power";
            return Math.Min(offeredMJ, consumed * HeatPerLitre);
        }

        internal void ShowReading(FieldReading snapshot)
        {
            reading = snapshot;
            if (feed != null) { feed.RefreshCustomInfo(); feed.SetDetailedInfoDirty(); }
        }

        private void Info(IMyTerminalBlock block, StringBuilder text)
        {
            text.AppendLine("Duplex end: Brayton circuit. Conveyor end: this ship's hydrogen and any connected plasma tank.");
            text.AppendLine("Charges automatically while its circuit has heat. No Stockpile needed; docked craft fill first.");
            if (reading != null)
                text.AppendFormat("{0}\nPlasma production: {1:N1} L/s\nIonizer demand: {2:N2} MW", reading.State, reading.LitresPerSecond, reading.Demand);
        }

        public override void Close()
        {
            if (feed != null) feed.AppendingCustomInfo -= Info;
            if (registered && MyAPIGateway.Session != null) Register(null);
            if (native != null)
            {
                var power = MyResourceDistributorComponent.ElectricityId;
                sink.SetRequiredInputFuncByType(power, native);
                sink.SetMaxRequiredInputByType(power, initialMax);
            }
        }
    }
}
