using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using VRage.Game.ModAPI;

namespace ShipCoreFramework
{
    internal partial class GridComponent
    {
        private bool TryApplyLimitsOnAdd(IMySlimBlock block, bool limitBasedPunish)
        {
            if (GroupComponent.Deactivated) return true;

            var authoritative = Session.IsServer;
            var firstOwner = Grid?.BigOwners.FirstOrDefault() ?? 0;
            var deferPunishment = GroupComponent.IsLimitPunishmentDeferred();

            var blockKey = KeyOf(block);
            var matches = GroupComponent.ShipCore.GetBlockLimitMatches(blockKey);
            if (matches.Length == 0) return true;

            var directionReferenceBlock = GroupComponent.GetDirectionLockReferenceBlock();
            foreach (var match in matches)
            {
                var limit = match.Limit;
                var matchedBlockType = match.BlockType;
                var weight = matchedBlockType.CountWeight;
                if (weight <= 0d) continue;

                var evaluateLimit = GroupComponent.ShouldEvaluateBlockLimit(limit);
                var forceShutOff = authoritative && !deferPunishment && GroupComponent.ShouldForceLimitedBlocksOff(limit);

                var directionIndex = -1;
                var facing = DirectionType.Forward;
                if (limit.HasDirectionalBudget && directionReferenceBlock != null &&
                    GroupComponent.TryResolveBlockFacing(directionReferenceBlock, block,
                        matchedBlockType.PrimaryDirection, out facing))
                    directionIndex = (int)facing;

                if (forceShutOff) block.WhackABlock(PunishmentType.ShutOff);

                var directionalSubgridBlocked = GroupComponent.IsDirectionalSubgridBlocked(
                    directionReferenceBlock, block, limit, blockKey);
                if (evaluateLimit && directionReferenceBlock != null && (directionalSubgridBlocked ||
                    !GroupComponent.IsValidDirection(directionReferenceBlock, block,
                        limit.GetAllowedDirections(blockKey), authoritative,
                        matchedBlockType.PrimaryDirection)))
                {
                    if (authoritative && !deferPunishment)
                    {
                        Utils.ShowNotification(Utils.GetLocalizedBlockName(block) + " violated directional locking!");
                        block.WhackABlock(forceShutOff
                            ? PunishmentType.ShutOff
                            : limitBasedPunish ? limit.PunishmentType : PunishmentType.Delete);
                        if (!forceShutOff) return false;
                    }
                }

                var groupBucket = GroupComponent.Limits.GetOrAdd(limit, _ => new LimitBucket(0d));

                double localWeight;
                double directionWeight = 0d;
                lock (groupBucket.BucketLock)
                {
                    localWeight = groupBucket.TotalWeight - groupBucket.ConnectorWeight;
                    if (directionIndex >= 0)
                        directionWeight = groupBucket.DirectionWeights[directionIndex];
                }

                var directionMax = limit.GetMaxCountForDirection(facing);
                if (evaluateLimit && directionIndex >= 0 && directionMax >= 0f && directionWeight + weight > directionMax &&
                    authoritative && !deferPunishment)
                {
                    var directionMessage = Utils.GetLocalizedBlockName(block) + " violates directional Block limit " +
                                           limit.Name + " (" + facing + "): " +
                                           (directionWeight + weight) + "/" + directionMax;
                    if (firstOwner != 0) Utils.ShowNotification(directionMessage, firstOwner);
                    else Utils.ShowNotification(directionMessage);
                    var directionPunishment = forceShutOff
                        ? PunishmentType.ShutOff
                        : limitBasedPunish ? limit.PunishmentType : PunishmentType.Delete;
                    block.WhackABlock(directionPunishment);
                    if (directionPunishment == PunishmentType.Delete ||
                        directionPunishment == PunishmentType.DeleteWithoutRefund ||
                        directionPunishment == PunishmentType.Explode)
                        return false;
                }

                if (evaluateLimit && authoritative && !deferPunishment)
                {
                    var effectiveMaxCount = GroupComponent.GetEffectiveMaxCount(limit);
                    if (localWeight + weight > effectiveMaxCount)
                    {
                        var message = Utils.GetLocalizedBlockName(block) + " violates Block limit " + limit.Name + ": " +
                                      (localWeight + weight) + "/" + effectiveMaxCount;
                        if (firstOwner != 0) Utils.ShowNotification(message, firstOwner);
                        else Utils.ShowNotification(message);
                        var punishmentType = forceShutOff
                            ? PunishmentType.ShutOff
                            : limitBasedPunish ? limit.PunishmentType : PunishmentType.Delete;
                        block.WhackABlock(punishmentType);

                        if (punishmentType == PunishmentType.Delete ||
                            punishmentType == PunishmentType.DeleteWithoutRefund ||
                            punishmentType == PunishmentType.Explode)
                            return false;
                    }
                }

                var gridBucket = Limits.GetOrAdd(limit, _ => new LimitBucket(0d));

                lock (gridBucket.BucketLock)
                {
                    gridBucket.TotalWeight += weight;
                    if (directionIndex >= 0) gridBucket.DirectionWeights[directionIndex] += weight;
                    gridBucket.Members.Add(block);
                }

                lock (groupBucket.BucketLock)
                {
                    groupBucket.TotalWeight += weight;
                    if (directionIndex >= 0) groupBucket.DirectionWeights[directionIndex] += weight;
                    groupBucket.Members.Add(block);
                }
            }

            return true;
        }

        internal ConcurrentDictionary<BlockLimit, LimitBucket> BuildLimitsSnapshot(GroupComponent group,
            DirectionReferenceSnapshot directionReference)
        {
            var result = new ConcurrentDictionary<BlockLimit, LimitBucket>();

            var shipCore = group.ShipCore;
            var blockLimits = shipCore.BlockLimits;
            if (blockLimits == null || blockLimits.Length == 0) return result;

            List<IMySlimBlock> blocksCopy;
            lock (_blocksLock)
            {
                blocksCopy = new List<IMySlimBlock>(_blocks.Keys);
            }

            foreach (var limit in blockLimits)
                if (limit != null) result.GetOrAdd(limit, _ => new LimitBucket(0d));

            foreach (var block in blocksCopy)
            {
                if (block == null || block.IsMovedBySplit || block.CubeGrid == null) continue;

                foreach (var match in shipCore.GetBlockLimitMatches(KeyOf(block)))
                {
                    var limit = match.Limit;
                    var matchedBlockType = match.BlockType;
                    double weight = matchedBlockType.CountWeight;
                    if (weight <= 0d) continue;

                    LimitBucket bucket;
                    if (!result.TryGetValue(limit, out bucket)) continue;

                    bucket.TotalWeight += weight;
                    DirectionType facing;
                    if (limit.HasDirectionalBudget &&
                        GroupComponent.TryResolveBlockFacing(directionReference, block,
                            matchedBlockType.PrimaryDirection, out facing))
                        bucket.DirectionWeights[(int)facing] += weight;
                    bucket.Members.Add(block);
                }
            }

            return result;
        }
    }
}
