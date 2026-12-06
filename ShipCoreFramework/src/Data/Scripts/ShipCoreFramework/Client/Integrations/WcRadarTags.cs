using System;
using VRage;
using VRage.Game.Entity;
using VRage.Game.ModAPI;
using VRage.ModAPI;
using VRageMath;
using WCRadar.Api;

namespace ShipCoreFramework
{
    /// <summary>
    /// Adds the active core's radar tag after the faction tag on WC Radar contacts,
    /// e.g. "ABC Frigate - Ship Name". Grids without a core get the selected No Core tag.
    /// </summary>
    internal static class WcRadarTags
    {
        private const string ProviderKey = "ShipCoreFramework";
        private static WcRadarTagApi _api;

        internal static void Load()
        {
            var api = new WcRadarTagApi();
            _api = api;
            api.Load(() => api.RegisterTagProvider(ProviderKey, GetTag));
        }

        internal static void Unload()
        {
            if (_api == null) return;
            _api.Unload();
            _api = null;
        }

        private static MyTuple<string, MyRelationsBetweenPlayers?, Color?, bool> GetTag(
            IMyEntity contact, long owner, bool isThreat)
        {
            var none = default(MyTuple<string, MyRelationsBetweenPlayers?, Color?, bool>);
            try
            {
                var grid = contact as IMyCubeGrid;
                var config = Session.Config;
                if (grid == null || config == null || Session.IsShuttingDown) return none;

                // ShipCore resolves to the selected No Core profile when the group has no active core.
                var core = grid.GetGroupComponent()?.ShipCore;
                if (core == null) return none;

                // No relation or color: the tag takes the label's color. True puts it after the faction tag.
                return new MyTuple<string, MyRelationsBetweenPlayers?, Color?, bool>(
                    core.ResolvedRadarTag, null, null, true);
            }
            catch (Exception e)
            {
                // Radar drops a provider that throws, so swallow transient group-change failures here.
                Utils.Log("WC Radar tag lookup failed: " + e.Message, 3);
                return none;
            }
        }
    }
}
