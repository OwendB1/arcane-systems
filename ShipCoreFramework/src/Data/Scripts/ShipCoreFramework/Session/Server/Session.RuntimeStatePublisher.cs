using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage.Game.ModAPI;
using VRageMath;

namespace ShipCoreFramework
{
    public partial class Session
    {
        private const int RuntimeStatePacketTargetBytes = Networking.MaxPacketBytes - 64 * 1024;
        private const int RuntimeStateSyncIntervalTicks = 120;
        private const int RuntimeStateRequestCooldownTicks = 300;
        private const long ConfigRequestCooldownTimeTicks = 5 * TimeSpan.TicksPerSecond;
        // Scanning every group for liveness is O(groups + grids); at 60Hz that is pure overhead.
        // 120 is a multiple of this, so the full-snapshot tick always includes a fresh scan.
        private const int RuntimeStateRemovalScanIntervalTicks = 30;
        // Used only when session settings are unavailable, and matches the stock SyncDistance
        // default. Never fall back to "no filtering", because that would publish the whole
        // world to every client.
        private const double RuntimeStateFallbackRangeMeters = 3000d;
        private static int _runtimeStateSequence;
        private static int _runtimeStateRevision;
        private static readonly ConcurrentDictionary<GroupComponent, byte> RuntimeStateDirty =
            new ConcurrentDictionary<GroupComponent, byte>();
        private static readonly ConcurrentDictionary<GroupComponent, RuntimeStateIdentity> RuntimeStateKnown =
            new ConcurrentDictionary<GroupComponent, RuntimeStateIdentity>();
        private static readonly Dictionary<ulong, int> RuntimeStateRequestTicks =
            new Dictionary<ulong, int>();
        private static readonly Dictionary<ulong, long> ConfigRequestTimes =
            new Dictionary<ulong, long>();
        // Reused scratch buffers. Everything here runs on the game thread, and the delta path
        // runs every tick, so per-tick allocation is worth avoiding.
        private static readonly List<IMyPlayer> RuntimeStatePlayerBuffer = new List<IMyPlayer>();
        private static readonly List<RuntimeStateRecipient> RuntimeStateRecipientBuffer =
            new List<RuntimeStateRecipient>();
        private static readonly List<GroupRuntimeState> RuntimeStateVisibleBuffer =
            new List<GroupRuntimeState>();

        private void RunRuntimeStateSyncTick()
        {
            if (!IsServer || !MpActive) return;
            if (CurrentTick % RuntimeStateRemovalScanIntervalTicks == 0) QueueRemovedRuntimeStates();
            var fullSnapshot = CurrentTick % RuntimeStateSyncIntervalTicks == 0;
            if (!fullSnapshot && RuntimeStateDirty.IsEmpty) return;

            var recipients = CollectRuntimeStateRecipients();
            var dirtyGroups = CaptureRuntimeStateDirty();
            if (recipients.Count == 0)
            {
                RuntimeStateKnown.Clear();
                return;
            }

            var rangeSquared = GetRuntimeStateRangeSquared();

            if (fullSnapshot)
            {
                int sequence;
                int revision;
                var entries = BuildRuntimeStateEntries(recipients, rangeSquared, true, out sequence, out revision);
                var payloadSets = new List<RuntimeStatePayloadSet>();
                for (var i = 0; i < recipients.Count; i++)
                {
                    var recipient = recipients[i];
                    var visible = FilterRuntimeStates(entries, recipient.Position, rangeSquared);
                    // An empty snapshot still has to go out: the client clears and rebuilds its
                    // store on every snapshot, so this is what drops states left behind by a
                    // player who moved away from everything.
                    SendRuntimeStatePayloadsTo(GetRuntimeStatePayloads(payloadSets, visible, sequence, revision),
                        recipient.SteamId);
                }
                return;
            }

            var deltaEntries = BuildRuntimeStateDeltaEntries(dirtyGroups, recipients, rangeSquared);
            if (deltaEntries.Count == 0) return;
            for (var i = 0; i < recipients.Count; i++)
            {
                var recipient = recipients[i];
                var visible = FilterRuntimeStates(deltaEntries, recipient.Position, rangeSquared);
                if (visible.Count == 0) continue;
                SendRuntimeStatePayloadsTo(BuildRuntimeStateDeltaPayloads(visible), recipient.SteamId);
            }
        }

        internal static void SendRuntimeStateTo(ulong steamId)
        {
            if (!IsServer || steamId == 0 || Networking == null) return;
            int lastRequestTick;
            if (RuntimeStateRequestTicks.TryGetValue(steamId, out lastRequestTick) &&
                CurrentTick - lastRequestTick < RuntimeStateRequestCooldownTicks)
                return;
            // Only burn the cooldown once we can actually answer. A client that asks before
            // its player entity is registered would otherwise wait out the full cooldown.
            Vector3D viewer;
            if (!TryGetPlayerPosition(steamId, out viewer)) return;
            RuntimeStateRequestTicks[steamId] = CurrentTick;

            int sequence;
            int revision;
            var viewers = RuntimeStateRecipientBuffer;
            viewers.Clear();
            viewers.Add(new RuntimeStateRecipient { SteamId = steamId, Position = viewer });
            var rangeSquared = GetRuntimeStateRangeSquared();
            var entries = BuildRuntimeStateEntries(viewers, rangeSquared, false, out sequence, out revision);
            var visible = FilterRuntimeStates(entries, viewer, rangeSquared);
            SendRuntimeStatePayloadsTo(BuildRuntimeStatePayloads(visible, sequence, revision), steamId);
        }

        internal static bool CanServeConfigRequest(ulong steamId)
        {
            if (!IsServer || steamId == 0) return false;
            var now = DateTime.UtcNow.Ticks;
            long lastRequestTime;
            if (ConfigRequestTimes.TryGetValue(steamId, out lastRequestTime) &&
                now >= lastRequestTime && now - lastRequestTime < ConfigRequestCooldownTimeTicks)
                return false;
            ConfigRequestTimes[steamId] = now;
            return true;
        }

        internal static void ResetRuntimeStateSync()
        {
            RuntimeStateRequestTicks.Clear();
            ConfigRequestTimes.Clear();
            RuntimeStateDirty.Clear();
            RuntimeStateKnown.Clear();
            _runtimeStateSequence = 0;
            _runtimeStateRevision = 0;
        }

        internal static void MarkRuntimeStateDirty(GroupComponent group)
        {
            if (!IsServer || group == null || IsShuttingDown) return;
            RuntimeStateDirty[group] = 0;
        }

        private static List<GroupComponent> CaptureRuntimeStateDirty()
        {
            var groups = new List<GroupComponent>();
            foreach (var pair in RuntimeStateDirty)
            {
                byte discarded;
                if (RuntimeStateDirty.TryRemove(pair.Key, out discarded)) groups.Add(pair.Key);
            }
            return groups;
        }

        private static void QueueRemovedRuntimeStates()
        {
            if (RuntimeStateKnown.IsEmpty) return;
            foreach (var pair in RuntimeStateKnown)
            {
                GroupComponent active;
                if (pair.Key.MyGroup == null || !GroupDict.TryGetValue(pair.Key.MyGroup, out active) ||
                    !ReferenceEquals(active, pair.Key) || !pair.Key.CanBuildRuntimeState())
                    RuntimeStateDirty[pair.Key] = 0;
            }
        }

        // ---- relevance ----------------------------------------------------------------

        /// <summary>
        /// Squared broadcast radius, bounded by SyncDistance. That is the radius at which the
        /// engine replicates grid entities to a client, so beyond it the client has no entity
        /// to attach state to and could not observe the grid by any means.
        /// </summary>
        private static double GetRuntimeStateRangeSquared()
        {
            var settings = MyAPIGateway.Session == null ? null : MyAPIGateway.Session.SessionSettings;
            double range = settings == null ? 0 : settings.SyncDistance;
            if (range <= 0d) range = RuntimeStateFallbackRangeMeters;
            return range * range;
        }

        private static List<RuntimeStateRecipient> CollectRuntimeStateRecipients()
        {
            RuntimeStatePlayerBuffer.Clear();
            MyAPIGateway.Players.GetPlayers(RuntimeStatePlayerBuffer);
            var recipients = RuntimeStateRecipientBuffer;
            recipients.Clear();
            for (var i = 0; i < RuntimeStatePlayerBuffer.Count; i++)
            {
                var player = RuntimeStatePlayerBuffer[i];
                if (player == null || player.SteamUserId == 0) continue;
                if (LocalPlayer != null && player.SteamUserId == LocalPlayer.SteamUserId) continue;
                recipients.Add(new RuntimeStateRecipient
                {
                    SteamId = player.SteamUserId,
                    Position = player.GetPosition()
                });
            }
            return recipients;
        }

        private static bool TryGetPlayerPosition(ulong steamId, out Vector3D position)
        {
            position = Vector3D.Zero;
            if (steamId == 0) return false;
            RuntimeStatePlayerBuffer.Clear();
            MyAPIGateway.Players.GetPlayers(RuntimeStatePlayerBuffer);
            for (var i = 0; i < RuntimeStatePlayerBuffer.Count; i++)
            {
                var player = RuntimeStatePlayerBuffer[i];
                if (player == null || player.SteamUserId != steamId) continue;
                position = player.GetPosition();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Whether any viewer could be told about a group at these positions. Checked before the
        /// state is built: building one costs far more than the distance tests, and most groups on
        /// a populated world are out of range of everybody.
        /// </summary>
        private static bool IsInRangeOfAnyViewer(GroupComponent.CachedGridState[] grids,
            List<RuntimeStateRecipient> viewers, double rangeSquared)
        {
            for (var i = 0; i < viewers.Count; i++)
            {
                var position = viewers[i].Position;
                for (var j = 0; j < grids.Length; j++)
                    if (Vector3D.DistanceSquared(grids[j].Position, position) <= rangeSquared) return true;
            }
            return false;
        }

        /// <summary>
        /// Selects the states visible to one viewer. The distance test is written inline on
        /// purpose: the mod profiler rewriter wraps every mod method, property and lambda in a
        /// try/finally with two profiler calls, which also blocks JIT inlining, so a leaf
        /// helper called once per entry per player would cost far more than the arithmetic.
        /// Vector3D comes from the game binaries and is not rewritten.
        /// Returns a shared buffer, valid until the next call.
        /// </summary>
        private static List<GroupRuntimeState> FilterRuntimeStates(List<RuntimeStateEntry> entries,
            Vector3D viewer, double rangeSquared)
        {
            var visible = RuntimeStateVisibleBuffer;
            visible.Clear();
            for (var i = 0; i < entries.Count; i++)
            {
                var grids = entries[i].Grids;
                if (grids == null) continue;
                for (var j = 0; j < grids.Length; j++)
                {
                    if (Vector3D.DistanceSquared(grids[j].Position, viewer) > rangeSquared) continue;
                    visible.Add(entries[i].State);
                    break;
                }
            }
            return visible;
        }

        // ---- snapshot building --------------------------------------------------------

        /// <param name="replaceKnown">
        /// True when <paramref name="viewers"/> covers every recipient, so that the entries are the
        /// complete set of states clients hold. A snapshot for one player only adds to that set.
        /// </param>
        private static List<RuntimeStateEntry> BuildRuntimeStateEntries(List<RuntimeStateRecipient> viewers,
            double rangeSquared, bool replaceKnown, out int sequence, out int revision)
        {
            sequence = ++_runtimeStateSequence;
            revision = ++_runtimeStateRevision;
            var entries = new List<RuntimeStateEntry>();
            if (replaceKnown) RuntimeStateKnown.Clear();
            foreach (var pair in GroupDict)
            {
                var group = pair.Value;
                if (group == null) continue;
                var grids = group.GetCurrentGridStates();
                if (!IsInRangeOfAnyViewer(grids, viewers, rangeSquared)) continue;
                var state = group.BuildRuntimeState(revision);
                if (state == null) continue;
                entries.Add(new RuntimeStateEntry { State = state, Grids = grids });
                RuntimeStateKnown[group] = new RuntimeStateIdentity(state.GroupId, state.GridIds, grids);
            }
            // Non-capturing lambda, so Roslyn caches the delegate in a static. Naming
            // Comparison<T> directly is rejected by the mod whitelist.
            entries.Sort((left, right) => left.State.GroupId.CompareTo(right.State.GroupId));
            return entries;
        }

        /// <summary>
        /// Players standing together usually see the same groups, so their snapshots are
        /// byte-identical. Reuses the payloads of an earlier recipient with the same visible set.
        /// </summary>
        private static List<byte[]> GetRuntimeStatePayloads(List<RuntimeStatePayloadSet> payloadSets,
            List<GroupRuntimeState> visible, int sequence, int revision)
        {
            for (var i = 0; i < payloadSets.Count; i++)
            {
                var states = payloadSets[i].States;
                if (states.Length != visible.Count) continue;
                var index = 0;
                // Both lists are filtered from the same sorted entries, so equal sets have equal order.
                while (index < states.Length && ReferenceEquals(states[index], visible[index])) index++;
                if (index == states.Length) return payloadSets[i].Payloads;
            }

            var payloads = BuildRuntimeStatePayloads(visible, sequence, revision);
            payloadSets.Add(new RuntimeStatePayloadSet { States = visible.ToArray(), Payloads = payloads });
            return payloads;
        }

        private static List<byte[]> BuildRuntimeStatePayloads(List<GroupRuntimeState> states,
            int sequence, int revision)
        {
            // The batch count is part of every packet. It is known up front unless a batch turns
            // out to be oversized, so the bytes that get measured can also be the bytes sent.
            var batchCount = Math.Max(1, (states.Count + RuntimeStateBatchSize - 1) / RuntimeStateBatchSize);
            var payloads = new List<byte[]>(batchCount);
            for (var batchIndex = 0; batchIndex < batchCount; batchIndex++)
            {
                var offset = batchIndex * RuntimeStateBatchSize;
                byte[] bytes;
                if (!Networking.TrySerializePacket(new PacketRuntimeState
                    {
                        Sequence = sequence,
                        SnapshotRevision = revision,
                        BatchIndex = batchIndex,
                        BatchCount = batchCount,
                        States = CopyRuntimeStates(states, offset,
                            Math.Min(RuntimeStateBatchSize, states.Count - offset))
                    }, out bytes) || bytes.Length > RuntimeStatePacketTargetBytes)
                    return BuildSplitRuntimeStatePayloads(states, sequence, revision);
                payloads.Add(bytes);
            }
            return payloads;
        }

        private static GroupRuntimeState[] CopyRuntimeStates(List<GroupRuntimeState> states, int offset, int count)
        {
            if (count <= 0) return Array.Empty<GroupRuntimeState>();
            var batch = new GroupRuntimeState[count];
            states.CopyTo(offset, batch, 0, count);
            return batch;
        }

        private static List<byte[]> BuildSplitRuntimeStatePayloads(List<GroupRuntimeState> states,
            int sequence, int revision)
        {
            var packets = new List<PacketRuntimeState>();
            for (var offset = 0; offset < states.Count; offset += RuntimeStateBatchSize)
            {
                var count = Math.Min(RuntimeStateBatchSize, states.Count - offset);
                AddSizedRuntimeStateBatch(packets, states, offset, count, sequence, revision);
            }
            if (packets.Count == 0)
                packets.Add(new PacketRuntimeState
                {
                    Sequence = sequence,
                    SnapshotRevision = revision,
                    States = Array.Empty<GroupRuntimeState>()
                });
            for (var i = 0; i < packets.Count; i++)
            {
                packets[i].BatchIndex = i;
                packets[i].BatchCount = packets.Count;
            }
            var payloads = new List<byte[]>(packets.Count);
            for (var i = 0; i < packets.Count; i++)
            {
                byte[] bytes;
                if (Networking.TrySerializePacket(packets[i], out bytes)) payloads.Add(bytes);
            }
            return payloads;
        }

        private static void AddSizedRuntimeStateBatch(List<PacketRuntimeState> packets,
            List<GroupRuntimeState> states, int offset, int count, int sequence, int revision)
        {
            var packet = new PacketRuntimeState
            {
                Sequence = sequence,
                SnapshotRevision = revision,
                States = CopyRuntimeStates(states, offset, count)
            };
            var bytes = MyAPIGateway.Utilities.SerializeToBinary<PacketBase>(packet);
            if (bytes != null && bytes.Length <= RuntimeStatePacketTargetBytes)
            {
                packets.Add(packet);
                return;
            }

            if (count > 1)
            {
                var firstCount = count / 2;
                AddSizedRuntimeStateBatch(packets, states, offset, firstCount, sequence, revision);
                AddSizedRuntimeStateBatch(packets, states, offset + firstCount, count - firstCount, sequence, revision);
                return;
            }

            Utils.Log("Runtime state skipped for oversized group " + states[offset].GroupId + ".", 1);
        }

        // ---- delta building -----------------------------------------------------------

        private static List<RuntimeStateEntry> BuildRuntimeStateDeltaEntries(List<GroupComponent> dirtyGroups,
            List<RuntimeStateRecipient> viewers, double rangeSquared)
        {
            var revision = ++_runtimeStateRevision;
            var entries = new List<RuntimeStateEntry>();
            for (var i = 0; i < dirtyGroups.Count; i++)
            {
                var group = dirtyGroups[i];
                var grids = group.GetCurrentGridStates();
                // Nobody could receive this update. A group that is gone still has to fall through
                // to the tombstone below, which is filtered by where clients last saw it.
                if (group.CanBuildRuntimeState() && !IsInRangeOfAnyViewer(grids, viewers, rangeSquared)) continue;
                var state = group.BuildRuntimeState(revision);
                if (state != null)
                {
                    entries.Add(new RuntimeStateEntry { State = state, Grids = grids });
                    RuntimeStateKnown[group] = new RuntimeStateIdentity(state.GroupId, state.GridIds, grids);
                    continue;
                }

                RuntimeStateIdentity identity;
                if (!RuntimeStateKnown.TryRemove(group, out identity)) continue;
                // A tombstone is filtered against the group's last known position, so a removal
                // is only announced to players who were close enough to have been told about it.
                entries.Add(new RuntimeStateEntry
                {
                    State = new GroupRuntimeState
                    {
                        GroupId = identity.GroupId,
                        Revision = revision,
                        GridIds = identity.GridIds,
                        Removed = true
                    },
                    Grids = identity.Grids
                });
            }
            RemoveSupersededTombstones(entries);
            // Non-capturing lambda, so Roslyn caches the delegate in a static. Naming
            // Comparison<T> directly is rejected by the mod whitelist.
            entries.Sort((left, right) => left.State.GroupId.CompareTo(right.State.GroupId));
            return entries;
        }

        private static void RemoveSupersededTombstones(List<RuntimeStateEntry> entries)
        {
            var activeGroupIds = new HashSet<long>();
            for (var i = 0; i < entries.Count; i++)
                if (!entries[i].State.Removed) activeGroupIds.Add(entries[i].State.GroupId);
            for (var i = entries.Count - 1; i >= 0; i--)
                if (entries[i].State.Removed && activeGroupIds.Contains(entries[i].State.GroupId))
                    entries.RemoveAt(i);
        }

        private static List<byte[]> BuildRuntimeStateDeltaPayloads(List<GroupRuntimeState> states)
        {
            var payloads = new List<byte[]>();
            for (var offset = 0; offset < states.Count; offset += RuntimeStateBatchSize)
            {
                var count = Math.Min(RuntimeStateBatchSize, states.Count - offset);
                AddSizedRuntimeStateDelta(payloads, states, offset, count);
            }
            return payloads;
        }

        private static void AddSizedRuntimeStateDelta(List<byte[]> payloads,
            List<GroupRuntimeState> states, int offset, int count)
        {
            byte[] bytes;
            if (Networking.TrySerializePacket(new PacketRuntimeStateDelta
                {
                    States = CopyRuntimeStates(states, offset, count)
                }, out bytes) && bytes.Length <= RuntimeStatePacketTargetBytes)
            {
                payloads.Add(bytes);
                return;
            }
            if (count > 1)
            {
                var firstCount = count / 2;
                AddSizedRuntimeStateDelta(payloads, states, offset, firstCount);
                AddSizedRuntimeStateDelta(payloads, states, offset + firstCount, count - firstCount);
                return;
            }
            Utils.Log("Runtime delta skipped for oversized group " + states[offset].GroupId + ".", 1);
        }

        // ---- sending ------------------------------------------------------------------

        private static void SendRuntimeStatePayloadsTo(List<byte[]> payloads, ulong steamId)
        {
            if (Networking == null) return;
            for (var i = 0; i < payloads.Count; i++)
                Networking.SendSerializedToPlayer(payloads[i], steamId);
        }

        private struct RuntimeStatePayloadSet
        {
            internal GroupRuntimeState[] States;
            internal List<byte[]> Payloads;
        }

        private struct RuntimeStateRecipient
        {
            internal ulong SteamId;
            internal Vector3D Position;
        }

        private struct RuntimeStateEntry
        {
            internal GroupRuntimeState State;
            internal GroupComponent.CachedGridState[] Grids;
        }

        private sealed class RuntimeStateIdentity
        {
            internal readonly long GroupId;
            internal readonly long[] GridIds;
            internal readonly GroupComponent.CachedGridState[] Grids;

            internal RuntimeStateIdentity(long groupId, long[] gridIds,
                GroupComponent.CachedGridState[] grids)
            {
                GroupId = groupId;
                GridIds = gridIds == null ? Array.Empty<long>() : (long[])gridIds.Clone();
                // Not cloned: the cache is replaced wholesale rather than mutated in place, so
                // holding the reference gives a stable view of the group as it last existed.
                Grids = grids ?? Array.Empty<GroupComponent.CachedGridState>();
            }
        }
    }
}
