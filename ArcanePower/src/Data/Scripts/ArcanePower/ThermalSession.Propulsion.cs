using System;
using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage;
using VRageMath;

namespace ArcanePower
{
    public sealed partial class ThermalSession
    {
        // Local inter-mod registration. Only the simulation server can offer a budget.
        private const long PropulsionChannel = 0x41524350524f5001L;
        private readonly SortedDictionary<long, MyTuple<IMyFunctionalBlock, Func<double, double>>> propulsion =
            new SortedDictionary<long, MyTuple<IMyFunctionalBlock, Func<double, double>>>();
        internal const string ChargerSubtype = "ArcaneThrusters_RecoveryChargerLG";
        private static readonly ThermalModel Charger = Socket(ChargerSubtype, new Vector3I(3, 1, 1),
            new Vector3(3.75f, 0, 0), Vector3.Right);

        // Reactor heat reaches Arcane Thrusters only through recovery chargers,
        // which store it as plasma for any hydrogen thruster. The construction
        // guide resolves the same socket, so it can place and check chargers.
        internal static ThermalModel ModelFor(string subtype)
        { return subtype == Charger.Subtype ? Charger : null; }

        private static ThermalModel Socket(string subtype, Vector3I cells, Vector3 position, Vector3 normal)
        {
            return new ThermalModel { Subtype = subtype, Cells = cells, Kind = ThermalKind.Pipe,
                Ports = new[] { new ThermalPort("CO2", position, normal, Vector3.Up) } };
        }

        private void RegisterPropulsion(object message)
        {
            if (!(message is MyTuple<IMyFunctionalBlock, Func<double, double>>)) return;
            var load = (MyTuple<IMyFunctionalBlock, Func<double, double>>)message;
            var block = load.Item1;
            if (block == null || ModelFor(block.BlockDefinition.SubtypeName) == null) return;
            if (load.Item2 == null) propulsion.Remove(block.EntityId);
            else if (!block.MarkedForClose) propulsion[block.EntityId] = load;
        }

        private void AddPropulsionPorts(List<ThermalEndpoint> nodes, HashSet<long> grids, long owner)
        {
            foreach (var entry in propulsion.Values)
            {
                var block = entry.Item1;
                if (block.MarkedForClose || !grids.Contains(block.CubeGrid.EntityId)) continue;
                Matrix rotation;
                block.Orientation.GetMatrix(out rotation);
                var centre = ((VRage.Game.Entity.MyEntity)block).PositionComp.LocalMatrixRef.Translation;
                nodes.Add(ThermalEndpoint.At(block.EntityId, block.CubeGrid.EntityId, ModelFor(block.BlockDefinition.SubtypeName), rotation, centre,
                    block.IsFunctional && block.SlimBlock.BuildLevelRatio >= 1 && block.HasPlayerAccess(owner)));
            }
        }

        private bool IsPropulsion(ThermalModel model) { return model == Charger; }

        // One rule for every charger on a circuit: heat the coolers could not
        // remove (backlog, including cooldown heat) is offered first, then live
        // circuit heat ahead of the turbine. Live heat is paid fuel and is no longer
        // available to the turbine, so propulsion trades electricity for thrust.
        // Each charger receives one combined offer per frame, up to its rating.
        private void AllocatePropulsion(Reactor source, ThermalConnections circuit, ThermalLoopState loop,
            ref ThermalOutputGrant grant)
        {
            foreach (var endpoint in circuit.Nodes)
            {
                if (!IsPropulsion(endpoint.Model)) continue;
                var load = propulsion[endpoint.Id].Item2;
                const double cap = ChargerMJ;
                // Reserve before calling the other mod. A failed call must never
                // allow the same MJ to be offered to a second endpoint.
                double backlog = Math.Min(loop.ExcessMJ, cap);
                loop.ExcessMJ -= backlog;
                double fromBacklog = 0;
                if (grant != null && cap > backlog)
                {
                    grant = source.DivertPropulsion(grant, live =>
                    {
                        double offered = backlog + Math.Min(live, cap - backlog);
                        double used = Checked(load(offered), offered);
                        fromBacklog = Math.Min(used, backlog);
                        return used - fromBacklog;
                    });
                }
                else if (backlog > 0) fromBacklog = Checked(load(backlog), backlog);
                loop.ExcessMJ += backlog - fromBacklog;
                loop.RecoveredMW += fromBacklog * 60;
            }
        }

        private const double ChargerMJ = 1000.0 / 60;

        private static double Checked(double used, double offered)
        {
            if (!ThermalMath.Finite(used) || used < 0 || used > offered)
                throw new InvalidOperationException("Propulsion endpoint exceeded its heat offer");
            return used;
        }
    }
}
