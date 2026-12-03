using System;
using System.Collections.Generic;
using Sandbox.Definitions;
using Sandbox.Game;
using Sandbox.ModAPI;
using VRage.Game;
using VRage.Game.Entity;
using VRageMath;

namespace ArcaneThrusters
{
    // IsConnectedTo uses the inventory owner's real conveyor endpoint. An engine gets a
    // zero-volume anchor with no transfer flags, and only once its grid has plasma
    // storage, so vanilla thrusters on ordinary ships stay untouched. All gas stays in
    // native tanks.
    internal sealed class EngineFeed
    {
        private static readonly MyDefinitionId Hydrogen = MyDefinitionId.Parse("GasProperties/Hydrogen");

        // Plasma is charged hydrogen, so any thruster that burns hydrogen can spend it:
        // vanilla, Industrial and Reskin thrusters, other mods' engines and the Shuttle Main.
        internal static bool BurnsHydrogen(IMyThrust engine)
        {
            var definition = engine.SlimBlock.BlockDefinition as MyThrustDefinition;
            return definition != null && definition.FuelConverter != null
                && (MyDefinitionId)definition.FuelConverter.FuelId == Hydrogen;
        }

        private readonly IMyThrust engine;
        private readonly MyDefinitionId gas;
        private readonly List<IMyGasTank> tanks = new List<IMyGasTank>();
        private int nextScan;

        internal EngineFeed(IMyThrust block, MyDefinitionId gasType)
        {
            engine = block;
            gas = gasType;
        }

        internal double Draw(double litres, out double stored, out long network)
        {
            int frame = MyAPIGateway.Session.GameplayFrameCounter;
            if (frame >= nextScan)
            {
                tanks.Clear();
                var terminal = MyAPIGateway.TerminalActionsHelper.GetTerminalSystemForGrid(engine.CubeGrid);
                if (terminal != null) terminal.GetBlocksOfType(tanks, t =>
                    ((MyGasTankDefinition)t.SlimBlock.BlockDefinition).StoredGasId == gas);
                nextScan = frame + 60;
                if (tanks.Count > 0 && !engine.HasInventory)
                    engine.Components.Add<MyInventoryBase>(new MyInventory(0f, Vector3.Zero, (MyInventoryFlags)0));
            }
            double used = 0;
            stored = 0;
            network = 0;
            if (!engine.HasInventory) return 0;
            foreach (var tank in tanks)
            {
                if (tank.MarkedForClose || !tank.IsWorking || tank.Stockpile || !tank.HasPlayerAccess(engine.OwnerId)
                    || !tank.GetInventory().IsConnectedTo(engine.GetInventory())) continue;
                network ^= tank.EntityId;
                if (used < litres && tank.FilledRatio > 0)
                {
                    double before = tank.FilledRatio;
                    tank.ChangeFilledRatio(Math.Max(0, before - (litres - used) / tank.Capacity), true);
                    used += Math.Max(0, (before - tank.FilledRatio) * tank.Capacity);
                }
                stored += tank.Capacity * tank.FilledRatio;
            }
            return Math.Min(used, litres);
        }
    }
}
