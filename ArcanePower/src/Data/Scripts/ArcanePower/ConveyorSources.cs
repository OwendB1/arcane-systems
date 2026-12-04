using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage.Game.ModAPI;

namespace ArcanePower
{
    // One immutable candidate list per logical group. An in-progress sweep can
    // finish using its old list because it checks access and connectivity live.
    internal sealed class ConveyorSources
    {
        private static readonly Dictionary<IMyGridGroupData, ConveyorSources> groups =
            new Dictionary<IMyGridGroupData, ConveyorSources>();
        private readonly HashSet<IMyCubeGrid> grids = new HashSet<IMyCubeGrid>();
        private IMyGridGroupData group;
        private List<IMyTerminalBlock> candidates;
        private int users;

        private ConveyorSources(IMyGridGroupData group)
        {
            this.group = group;
            foreach (var grid in group.GetGrids(new List<IMyCubeGrid>())) GridAdded(group, grid, null);
            group.OnGridAdded += GridAdded;
            group.OnGridRemoved += GridRemoved;
            group.OnReleased += Released;
        }

        internal static List<IMyTerminalBlock> For(IMyCubeGrid grid, ref ConveyorSources cache)
        {
            var group = MyAPIGateway.GridGroups.GetGridGroup(GridLinkTypeEnum.Logical, grid);
            if (cache == null || cache.group != group || group == null)
            {
                Release(ref cache);
                if (group == null) return null;
                if (!groups.TryGetValue(group, out cache)) groups[group] = cache = new ConveyorSources(group);
                cache.users++;
            }
            if (cache.candidates == null)
            {
                var terminal = MyAPIGateway.TerminalActionsHelper.GetTerminalSystemForGrid(grid);
                if (terminal == null) return null;
                var blocks = new List<IMyTerminalBlock>();
                terminal.GetBlocksOfType<IMyTerminalBlock>(blocks, b => !(b is IMyReactor));
                cache.candidates = blocks;
            }
            return cache.candidates;
        }

        internal static void Release(ref ConveyorSources cache)
        {
            if (cache == null) return;
            if (--cache.users == 0 && cache.group != null) cache.Released(cache.group);
            cache = null;
        }

        private void GridAdded(IMyGridGroupData addedTo, IMyCubeGrid grid, IMyGridGroupData removedFrom)
        {
            if (!grids.Add(grid)) return;
            grid.OnBlockAdded += TerminalChanged;
            grid.OnBlockRemoved += TerminalChanged;
            candidates = null;
        }

        private void GridRemoved(IMyGridGroupData removedFrom, IMyCubeGrid grid, IMyGridGroupData addedTo)
        {
            if (!grids.Remove(grid)) return;
            grid.OnBlockAdded -= TerminalChanged;
            grid.OnBlockRemoved -= TerminalChanged;
            candidates = null;
        }

        private void TerminalChanged(IMySlimBlock slim)
        {
            if (slim.FatBlock is IMyTerminalBlock) candidates = null;
        }

        private void Released(IMyGridGroupData released)
        {
            released.OnGridAdded -= GridAdded;
            released.OnGridRemoved -= GridRemoved;
            released.OnReleased -= Released;
            foreach (var grid in grids)
            {
                grid.OnBlockAdded -= TerminalChanged;
                grid.OnBlockRemoved -= TerminalChanged;
            }
            grids.Clear();
            groups.Remove(released);
            candidates = null;
            group = null;
        }
    }
}
