using System;
using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage;
using VRage.Game.Entity;
using VRage.ModAPI;
using VRageMath;

namespace WCRadar.Api
{
    /// <summary>
    /// Client for WC Radar's contact tags. Copy this file into your mod and use it on clients only.
    ///
    /// A tag is up to 8 characters of text that radar draws before or after a contact's faction tag,
    /// for example "UN" in "UN ABC - Ship Name" or "ABC UN - Ship Name". Radar asks each provider about each contact when it
    /// rebuilds its contact lists, about once a second, so providers should be cheap.
    /// If a provider throws, radar removes it for the rest of the session.
    ///
    ///   var radar = new WcRadarTagApi();
    ///   radar.Load(() => radar.RegisterTagProvider("MyMod", MyProvider)); // LoadData or BeforeStart
    ///   radar.Unload();                                                    // UnloadData
    ///
    ///   MyTuple&lt;string, MyRelationsBetweenPlayers?, Color?, bool&gt; MyProvider(IMyEntity contact, long owner, bool isThreat)
    ///
    /// MyRelationsBetweenPlayers is in VRage.Game.Entity.
    ///
    /// contact is a grid or a character. With "hide subgrids" on, a grid is the largest grid of its group.
    /// owner is the grid's BigOwners[0] or the character's controlling identity, or 0.
    /// isThreat is true for WeaponCore threats and false for obstructions (friendly grids, characters).
    ///
    /// Return default(...) for no tag. The tag is drawn in the color you return. If that is null, radar
    /// uses the player's own color for the relationship: friendly for Self and Allies, neutral for
    /// Neutral, enemy for Enemies. If both are null, the tag matches the rest of the label.
    /// The last value puts the tag after the faction tag when true, and before it when false.
    /// </summary>
    public class WcRadarTagApi
    {
        private const long Channel = 2957590632;
        private Action onReady;
        private Action<string, Func<IMyEntity, long, bool, MyTuple<string, MyRelationsBetweenPlayers?, Color?, bool>>> register;
        private Action<string> unregister;
        private readonly List<string> keys = new List<string>();

        public bool IsReady => register != null;

        /// <param name="onReady">Called each time radar sends its API. Register providers here.</param>
        public void Load(Action onReady = null)
        {
            this.onReady = onReady;
            MyAPIGateway.Utilities.RegisterMessageHandler(Channel, OnMessage);
            MyAPIGateway.Utilities.SendModMessage(Channel, "WCRadar.TagApi.Request");
        }

        public void Unload()
        {
            foreach (var key in keys)
                unregister?.Invoke(key);
            keys.Clear();
            MyAPIGateway.Utilities.UnregisterMessageHandler(Channel, OnMessage);
            onReady = null;
            register = null;
            unregister = null;
        }

        /// <summary>Registering the same key again replaces the earlier provider.</summary>
        public void RegisterTagProvider(string key, Func<IMyEntity, long, bool, MyTuple<string, MyRelationsBetweenPlayers?, Color?, bool>> provider)
        {
            if (register == null)
                return;
            register(key, provider);
            if (!keys.Contains(key))
                keys.Add(key);
        }

        public void UnregisterTagProvider(string key)
        {
            unregister?.Invoke(key);
            keys.Remove(key);
        }

        private void OnMessage(object obj)
        {
            var api = obj as Dictionary<string, Delegate>;
            if (api == null)
                return;
            Delegate d;
            register = api.TryGetValue("RegisterTagProvider", out d) ? d as Action<string, Func<IMyEntity, long, bool, MyTuple<string, MyRelationsBetweenPlayers?, Color?, bool>>> : null;
            unregister = api.TryGetValue("UnregisterTagProvider", out d) ? d as Action<string> : null;
            if (IsReady)
                onReady?.Invoke();
        }
    }
}
