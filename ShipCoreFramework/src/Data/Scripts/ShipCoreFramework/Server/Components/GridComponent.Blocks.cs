using System.Collections.Generic;
using System.Linq;
using Sandbox.ModAPI;
using VRage.Game.ModAPI;
using IMyTerminalBlock = Sandbox.ModAPI.IMyTerminalBlock;
using IMyShipMergeBlock = SpaceEngineers.Game.ModAPI.IMyShipMergeBlock;

namespace ShipCoreFramework
{
    internal partial class GridComponent
    {
        private static void RollBackCoreInitialization(GroupComponent groupComponent, CoreComponent coreComponent)
        {
            if (groupComponent != null && ReferenceEquals(groupComponent.MainCoreComponent, coreComponent))
                groupComponent.ResetCore();

            if (coreComponent != null)
                coreComponent.Clean();
        }

        private int _adminBypassTick = -1;
        private long _adminBypassBuilderId;
        private bool _adminBypass;

        // A paste, merge or split adds thousands of blocks from one builder within a tick, so the
        // player lookup and the notification happen once for them instead of once per block.
        private bool IsBuiltByLimitBypassingAdmin(long builderId)
        {
            var tick = Session.CurrentTick;
            if (_adminBypassTick == tick && _adminBypassBuilderId == builderId) return _adminBypass;

            _adminBypassTick = tick;
            _adminBypassBuilderId = builderId;
            _adminBypass = false;

            var players = new List<IMyPlayer>();
            MyAPIGateway.Players.GetPlayers(players);
            foreach (var player in players)
            {
                if (player.IdentityId != builderId) continue;

                _adminBypass = MyAPIGateway.Session.IsUserAdmin(player.SteamUserId)
                               && MyAPIGateway.Session.IsUserIgnorePCULimit(player.SteamUserId);
                break;
            }

            if (_adminBypass)
                Utils.ShowNotification("Block Was Placed By Admin, Block limits NOT Applied.");
            return _adminBypass;
        }

        private bool AddBlockAuthoritative(IMySlimBlock block, GroupComponent groupComponent,
            bool limitBasedPunish)
        {
            if (Grid.IsBlockTrasferInProgress)
                groupComponent.ScheduleBlockTransferReconcile();

            var bypassLimits = IsBuiltByLimitBypassingAdmin(block.BuiltBy);
            var functionalBlock = block.FatBlock as IMyFunctionalBlock;
            var isTrackedUpgradeModule = Utils.IsTrackedUpgradeModuleBlock(functionalBlock);
            var shipController = functionalBlock as IMyShipController;
            var contribution = GetBlockContribution(block);
            var isCoreBlock = Utils.IsCoreBlock(functionalBlock);
            if (!groupComponent.IsInitializingGrids || shipController != null)
                groupComponent.InvalidateGameThreadStateCache(
                    shipController != null && groupComponent.MainCoreComponent == null);
            if (isCoreBlock)
            {
                CoreComponent existingCore;
                if (CoreDictionary.TryGetValue(functionalBlock, out existingCore))
                    return false;

                var alreadyTrackedBlock = IsTrackedBlock(block);
                var newCore = new CoreComponent();
                var success = newCore.Init(functionalBlock, this, groupComponent);
                if (!success)
                {
                    groupComponent.ScheduleMissingCoreRescan();
                    return false;
                }

                if (!CoreDictionary.TryAdd(block.FatBlock, newCore))
                {
                    RollBackCoreInitialization(groupComponent, newCore);
                    return false;
                }

                if (!alreadyTrackedBlock)
                {
                    if (!bypassLimits && !TryApplyLimitsOnAdd(block, limitBasedPunish))
                    {
                        CoreComponent removedCore;
                        CoreDictionary.TryRemove(block.FatBlock, out removedCore);
                        RollBackCoreInitialization(groupComponent, newCore);
                        return false;
                    }

                    if (!AddTrackedBlock(block, contribution)) return false;

                    groupComponent.OnBlockAddedToGroup(block, contribution);
                }
            }
            else
            {
                if (IsTrackedBlock(block)) return false;
                if (functionalBlock is IMyBeacon) TrackBeacon(functionalBlock, groupComponent);
                if (isTrackedUpgradeModule) TrackUpgradeModule(functionalBlock, groupComponent);
                if (!bypassLimits && !limitBasedPunish && !groupComponent.IsLimitPunishmentDeferred())
                {
                    var firstBigOwner = Grid.BigOwners.FirstOrDefault();
                    var maxBlocks = groupComponent.GetEffectiveMaxBlocks();
                    var maxPCU = groupComponent.GetEffectiveMaxPCU();
                    var maxMass = groupComponent.GetEffectiveMaxMass();
                    var localizedBlockName = Utils.GetLocalizedBlockName(block);

                    if (groupComponent.GroupBlocksCount + 1 > maxBlocks && maxBlocks > 0)
                    {
                        Utils.ShowNotification(localizedBlockName + " violates MaxBlocks!", firstBigOwner);
                        block.RemoveAndRefund();
                        return false;
                    }

                    if (groupComponent.GroupPCU + contribution.Pcu > maxPCU && maxPCU > 0)
                    {
                        Utils.ShowNotification(localizedBlockName + " violates MaxPCU!", firstBigOwner);
                        block.RemoveAndRefund();
                        return false;
                    }

                    if (groupComponent.GroupMass + contribution.DryMass > maxMass && maxMass > 0f)
                    {
                        Utils.ShowNotification(localizedBlockName + " violates MaxMass!", firstBigOwner);
                        block.RemoveAndRefund();
                        return false;
                    }
                }

                if (!bypassLimits && !TryApplyLimitsOnAdd(block, limitBasedPunish)) return false;

                if (!AddTrackedBlock(block, contribution)) return false;

                if (shipController != null) TrackShipController(shipController);
                groupComponent.OnBlockAddedToGroup(block, contribution);

                if (functionalBlock != null) functionalBlock.EnabledChanged += FuncBlockOnEnabledChanged;
                if (shipController != null) shipController.PropertiesChanged += ShipControllerOnPropertiesChanged;

                var connector = block.FatBlock as IMyShipConnector;
                if (connector != null) TrackConnector(connector);

                var mergeBlock = block.FatBlock as IMyShipMergeBlock;
                if (mergeBlock != null) mergeBlock.MergeStateChanged += MergeBlockOnStateChanged;
            }

            if (isCoreBlock || isTrackedUpgradeModule ||
                shipController != null && groupComponent.MainCoreComponent == null)
                groupComponent.OnUpgradeModulesChanged();
            else if (!groupComponent.IsInitializingGrids && functionalBlock != null)
                CubeGridModifiers.ApplyModifiers(functionalBlock, groupComponent.Modifiers);

            return true;
        }

        private void RemoveBlockAuthoritative(IMySlimBlock block, GroupComponent groupComponent)
        {
            if (Grid.IsBlockTrasferInProgress)
                groupComponent.ScheduleBlockTransferReconcile();

            var functionalBlock = block.FatBlock as IMyFunctionalBlock;
            var shipController = functionalBlock as IMyShipController;
            CoreComponent value = null;
            var removedUpgradeModule = false;
            var removedNoCoreDirectionReferenceCandidate = shipController != null && groupComponent.MainCoreComponent == null;
            if (functionalBlock != null && CoreDictionary.TryRemove(functionalBlock, out value))
            {
                value.CoreDestroyed();
            }
            else
            {
                if (functionalBlock is IMyBeacon) UntrackBeacon(functionalBlock);
                if (Utils.IsTrackedUpgradeModuleBlock(functionalBlock))
                    removedUpgradeModule = UntrackUpgradeModule(functionalBlock);
                var limits = groupComponent.Limits;
                if (limits != null)
                {
                    var blockKey = KeyOf(block);
                    var directionReference = GroupComponent.CaptureDirectionReference(
                        groupComponent.GetDirectionLockReferenceBlock());

                    foreach (var kvp in limits)
                    {
                        var limit = kvp.Key;
                        if (limit == null) continue;

                        var matchedBlockType = limit.GetMatchingBlockType(blockKey);
                        var weight = matchedBlockType?.CountWeight ?? 0d;
                        if (weight <= 0d) continue;

                        var directionIndex = -1;
                        DirectionType facing;
                        if (limit.HasDirectionalBudget &&
                            GroupComponent.TryResolveBlockFacing(directionReference, block,
                                matchedBlockType.PrimaryDirection, out facing))
                            directionIndex = (int)facing;

                        LimitBucket gridBucket;
                        if (Limits.TryGetValue(limit, out gridBucket))
                            lock (gridBucket.BucketLock)
                            {
                                var idx = gridBucket.Members.IndexOf(block);
                                if (idx >= 0)
                                {
                                    gridBucket.Members.RemoveAt(idx);
                                    gridBucket.TotalWeight -= weight;
                                    if (directionIndex >= 0)
                                        gridBucket.DirectionWeights[directionIndex] -= weight;
                                }
                            }

                        LimitBucket groupBucket;
                        if (!groupComponent.Limits.TryGetValue(limit, out groupBucket)) continue;
                        lock (groupBucket.BucketLock)
                        {
                            var idx = groupBucket.Members.IndexOf(block);
                            if (idx < 0) continue;
                            groupBucket.Members.RemoveAt(idx);
                            groupBucket.TotalWeight -= weight;
                            if (directionIndex >= 0)
                                groupBucket.DirectionWeights[directionIndex] -= weight;
                        }
                    }
                }
            }

            // Only blocks that fully passed placement are in _blocks (and thus were counted via
            // OnBlockAddedToGroup). A rejected block still fires BlockRemoved when it's whacked, so
            // gate the count decrement on prior tracking to keep GroupBlocksCount in sync - otherwise
            // rejecting a placement drops the block count by one below its real value.
            TrackedContribution contribution;
            var wasTracked = RemoveTrackedBlock(block, out contribution);

            if (shipController != null) UntrackShipController(shipController);
            if (wasTracked)
                groupComponent.OnBlockRemovedFromGroup(block, contribution);

            if (functionalBlock != null && value == null) functionalBlock.EnabledChanged -= FuncBlockOnEnabledChanged;
            if (shipController != null) shipController.PropertiesChanged -= ShipControllerOnPropertiesChanged;

            var removedConnector = block.FatBlock as IMyShipConnector;
            if (removedConnector != null) UntrackConnector(removedConnector);

            var removedMergeBlock = block.FatBlock as IMyShipMergeBlock;
            if (removedMergeBlock != null) removedMergeBlock.MergeStateChanged -= MergeBlockOnStateChanged;

            if (value != null || removedUpgradeModule || removedNoCoreDirectionReferenceCandidate)
                groupComponent.OnUpgradeModulesChanged();
        }

        private void BlockIntegrityChanged(IMySlimBlock block)
        {
            int delta;
            if (!UpdateTrackedBlockPcu(block, out delta)) return;

            var groupComponent = GroupComponent;
            if (groupComponent != null) groupComponent.OnBlockPcuChanged(delta);
        }

        private void FuncBlockOnEnabledChanged(IMyTerminalBlock obj)
        {
            if (!Session.IsServer) return;
            var func = obj as IMyFunctionalBlock;
            if (func == null || !func.Enabled) return;

            var groupComponent = GroupComponent;
            if (groupComponent == null || groupComponent.Deactivated || groupComponent.IsIgnoredGroup()) return;
            if (groupComponent.IsLimitPunishmentDeferred()) return;

            if (groupComponent.ShouldForceLimitedBlocksOff())
            {
                foreach (var kv in Limits)
                {
                    var limit = kv.Key;
                    if (limit == null) continue;
                    if (!groupComponent.ShouldForceLimitedBlocksOff(limit)) continue;
                    if (!kv.Value.Members.Contains(obj.SlimBlock)) continue;

                    obj.SlimBlock.WhackABlock(PunishmentType.ShutOff);
                    return;
                }
            }

            foreach (var kv in Limits)
            {
                var limit = kv.Key;
                var bucket = kv.Value;

                if (!groupComponent.ShouldEvaluateBlockLimit(limit)) continue;
                if (!bucket.Members.Contains(obj.SlimBlock)) continue;

                if (groupComponent.DoesBlockViolateAllowedDirection(limit, obj.SlimBlock))
                {
                    obj.SlimBlock.WhackABlock(PunishmentType.ShutOff);
                    return;
                }

                LimitBucket groupBucket;
                if (!groupComponent.Limits.TryGetValue(limit, out groupBucket)) continue;

                if (limit.HasDirectionalBudget)
                {
                    var matchedBlockType = limit.GetMatchingBlockType(KeyOf(obj.SlimBlock));
                    DirectionType facing;
                    if (matchedBlockType != null && GroupComponent.TryResolveBlockFacing(
                            groupComponent.GetDirectionLockReferenceBlock(), obj.SlimBlock,
                            matchedBlockType.PrimaryDirection, out facing))
                    {
                        double directionalTotal;
                        lock (groupBucket.BucketLock)
                            directionalTotal = groupBucket.DirectionWeights[(int)facing];
                        var directionMax = limit.GetMaxCountForDirection(facing);
                        if (directionMax >= 0f && directionalTotal > directionMax)
                        {
                            obj.SlimBlock.WhackABlock(PunishmentType.ShutOff);
                            return;
                        }
                    }
                }

                double total;
                lock (groupBucket.BucketLock)
                {
                    total = groupBucket.TotalWeight - groupBucket.ConnectorWeight;
                }

                var effectiveMaxCount = groupComponent.GetEffectiveMaxCount(limit);
                if (total <= effectiveMaxCount) continue;

                var over = total - effectiveMaxCount;

                if (over <= 0d) break;
                obj.SlimBlock.WhackABlock(PunishmentType.ShutOff);
            }
        }
    }
}
