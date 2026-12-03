using System;
using System.Text;
using Sandbox.Common.ObjectBuilders;
using Sandbox.ModAPI;
using VRage.Game;
using VRage.Game.Components;
using VRage.ModAPI;
using VRage.ObjectBuilders;
using VRageMath;

namespace ArcaneThrusters
{
    // Attaches to every thruster and stays idle unless it burns hydrogen, so vanilla
    // hydrogen thrusters, their Industrial and Reskin variants and other mods' hydrogen
    // engines all boost on plasma.
    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_Thrust), false)]
    public sealed class PlasmaDrive : MyGameLogicComponent
    {
        // Each litre returns its charging heat at the shared rate (2,000 N.s).
        // A saturated native burn gets up to 50% extra thrust without writing the
        // ship core's multipliers.
        private const double ImpulsePerLitre = PropulsionRates.PlasmaImpulsePerLitre;
        private EngineFeed feed;
        private IMyThrust engine;
        private int sample;
        private double consumed, lastStored;
        private long lastNetwork;
        private bool sampled, arcane, boosting, subscribed, shownBoost;
        internal FieldReading Reading;

        public override void Init(MyObjectBuilder_EntityBase builder) { NeedsUpdate = MyEntityUpdateEnum.BEFORE_NEXT_FRAME; }

        public override void UpdateOnceBeforeFrame()
        {
            engine = (IMyThrust)Entity;
            if (engine.CubeGrid.Physics == null || !EngineFeed.BurnsHydrogen(engine)) return;
            if (MyAPIGateway.Session == null) { NeedsUpdate |= MyEntityUpdateEnum.BEFORE_NEXT_FRAME; return; }
            arcane = engine.BlockDefinition.SubtypeName.StartsWith("ArcaneThrusters_");
            engine.AppendingCustomInfo += Info;
            subscribed = true;
            if (arcane) engine.SetEmissiveParts("ArcanePlasmaBell", new Color(42, 152, 255), .12f);
            if (!MyAPIGateway.Multiplayer.IsServer) return;
            NeedsUpdate |= MyEntityUpdateEnum.EACH_FRAME;
        }

        public override void UpdateAfterSimulation()
        {
            var physics = engine.CubeGrid.Physics;
            // Plasma flows only while a pilot of this construct holds boost (BoostInput),
            // and only into engines firing at full demand in that moment. Partial
            // dampener corrections retain vanilla precision near zero speed.
            double measured = engine.IsWorking && physics != null && BoostInput.Active(engine.CubeGrid) ? engine.CurrentThrust : 0;
            double demand = Math.Max(0, measured - .9 * engine.MaxEffectiveThrust) * 5 / (60 * ImpulsePerLitre);
            // Engines that are not boosting publish nothing, so idle fleets cost no traffic.
            bool publish = (boosting || demand > 0) && ++sample >= 60;
            if (demand <= 0 && !publish) return;
            if (feed == null) feed = new EngineFeed(engine, RecoveryCharger.Plasma);
            double stored;
            long network;
            double used = feed.Draw(demand, out stored, out network);
            if (used > 0)
            {
                double force = used * ImpulsePerLitre * 60;
                physics.AddForce(MyPhysicsForceType.APPLY_WORLD_FORCE, (Vector3)(engine.WorldMatrix.Backward * force), null, null);
                RecordBoost(force);
                boosting = true;
            }
            consumed += used;
            if (!publish) return;
            bool active = consumed > .00001;
            sample = 0;
            boosting = active;
            // Only boosts are reported, plus the one hydrogen reading that ends them.
            if (!active && !shownBoost) { consumed = 0; return; }
            shownBoost = active;
            // Net withdrawal includes live charging and the other engines sharing these tanks.
            double withdrawal = lastStored - stored;
            double seconds = consumed <= .00001 || !sampled || network != lastNetwork ? -1
                : withdrawal > .00001 ? stored / withdrawal : -2;
            var snapshot = new FieldReading { EntityId = engine.EntityId, State = active ? "Plasma boost" : "Hydrogen",
                BurnSeconds = seconds, LitresPerSecond = consumed, ForceN = consumed * ImpulsePerLitre };
            ShowReading(snapshot);
            FieldTelemetry.Send(engine, snapshot);
            lastNetwork = network;
            lastStored = stored;
            sampled = active;
            consumed = 0;
        }

        internal static string Endurance(FieldReading r)
        {
            return r.BurnSeconds == -2 ? "sustained" : r.BurnSeconds < 0 ? "—" : Math.Ceiling(r.BurnSeconds) + " s";
        }

        private void RecordBoost(double force)
        {
            if (engine.MaxEffectiveThrust > 0) DrivePlume.Record(engine, force / (.5 * engine.MaxEffectiveThrust));
        }

        internal void ShowReading(FieldReading snapshot)
        {
            Reading = snapshot;
            if (engine == null) return;
            if (!MyAPIGateway.Multiplayer.IsServer) RecordBoost(snapshot.ForceN);
            if (arcane) engine.SetEmissiveParts("ArcanePlasmaBell", new Color(42, 152, 255), snapshot.ForceN > 0 ? 1f : .12f);
            engine.RefreshCustomInfo();
            engine.SetDetailedInfoDirty();
        }

        private void Info(IMyTerminalBlock block, StringBuilder text)
        {
            text.AppendLine("Arcane plasma boost: hold boost while piloting (Sprint/Shift by default; " + BoostBinding.Command + " bind to change).");
            if (Reading != null) text.AppendFormat("{0}\nAdditional thrust: {1:N0} N\nPlasma: {2:N1} L/s\nBurn remaining: {3}",
                Reading.State, Reading.ForceN, Reading.LitresPerSecond, Endurance(Reading));
        }

        public override void Close() { if (subscribed) engine.AppendingCustomInfo -= Info; }
    }
}
