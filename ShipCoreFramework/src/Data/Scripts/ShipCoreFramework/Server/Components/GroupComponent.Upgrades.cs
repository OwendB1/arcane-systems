using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Sandbox.ModAPI;
using MyCubeGrid = Sandbox.Game.Entities.MyCubeGrid;

namespace ShipCoreFramework
{
    internal partial class GroupComponent
    {
        private IEnumerable<UpgradeModuleComponent> GetUpgradeModules()
        {
            return GridDictionary.Values.SelectMany(gridComponent => gridComponent.GetUpgradeModuleComponentsCopy());
        }

        private static void MarkInvalidUpgradeModule(Dictionary<UpgradeModuleComponent, string> invalidModules,
            UpgradeModuleComponent module, string reason)
        {
            if (invalidModules == null || module == null) return;
            if (!invalidModules.ContainsKey(module))
                invalidModules[module] = reason;
        }

        // Immutable once published, so parallel batches can read it without a lock.
        private sealed class AllowedUpgradeModules
        {
            internal int Version;
            internal ModConfig Config;
            internal bool AllowUnattached;
            internal ShipCore ShipCore;
            internal CoreComponent MainCore;
            internal bool Deactivated;
            internal UpgradeModuleComponent[] Modules;
        }

        /// <summary>
        /// Call after a tracked module was added, removed or attached to another core.
        /// </summary>
        internal void MarkUpgradeModuleSetChanged()
        {
            Interlocked.Increment(ref _upgradeModuleSetVersion);
        }

        private bool HasUpgradeModules()
        {
            foreach (KeyValuePair<MyCubeGrid, GridComponent> pair in GridDictionary)
                if (pair.Value.HasUpgradeModuleComponents) return true;
            return false;
        }

        /// <summary>
        /// Resolves the modules that currently affect this group. Which modules are allowed is
        /// remembered until one of its inputs changes; whether they work is checked on every call,
        /// so evaluate this once per operation and hand the result to the ComputeEffective* overloads.
        /// </summary>
        internal IReadOnlyList<UpgradeModuleComponent> GetEffectiveUpgradeModules(bool requireFunctionalForEffects)
        {
            ModConfig config = Session.Config;
            if (config == null || config.UpgradeModules.Count == 0) return Array.Empty<UpgradeModuleComponent>();

            AllowedUpgradeModules allowed = GetAllowedUpgradeModules(config);
            UpgradeModuleComponent[] modules = allowed.Modules;
            if (!requireFunctionalForEffects || modules.Length == 0) return modules;

            bool requireParentCore = allowed.MainCore != null;
            List<UpgradeModuleComponent> functional = null;
            for (int i = 0; i < modules.Length; i++)
            {
                if (modules[i].IsFunctionalForEffects(requireParentCore))
                {
                    if (functional != null) functional.Add(modules[i]);
                    continue;
                }

                if (functional != null) continue;
                functional = new List<UpgradeModuleComponent>(modules.Length);
                for (int kept = 0; kept < i; kept++) functional.Add(modules[kept]);
            }

            return functional ?? (IReadOnlyList<UpgradeModuleComponent>)modules;
        }

        private AllowedUpgradeModules GetAllowedUpgradeModules(ModConfig config)
        {
            // Read before the modules, so a change while resolving makes the result stale.
            int version = Interlocked.CompareExchange(ref _upgradeModuleSetVersion, 0, 0);
            CoreComponent mainCore = MainCoreComponent;
            ShipCore shipCore = config.GetShipCoreByTypeId(mainCore?.SubtypeId ?? string.Empty);
            bool deactivated = Deactivated;
            bool allowUnattached = config.AllowUnattachedUpgradeModules;

            AllowedUpgradeModules cached = _allowedUpgradeModules;
            if (cached != null && cached.Version == version && ReferenceEquals(cached.Config, config) &&
                ReferenceEquals(cached.MainCore, mainCore) && ReferenceEquals(cached.ShipCore, shipCore) &&
                cached.Deactivated == deactivated && cached.AllowUnattached == allowUnattached)
                return cached;

            // Without a main core only unattached modules can apply, and only when the config allows it.
            bool canApply = (mainCore != null || !deactivated && allowUnattached) && HasUpgradeModules();
            AllowedUpgradeModules resolved = new AllowedUpgradeModules
            {
                Version = version,
                Config = config,
                AllowUnattached = allowUnattached,
                ShipCore = shipCore,
                MainCore = mainCore,
                Deactivated = deactivated,
                Modules = canApply
                    ? GetAllowedUpgradeModulesForCore(shipCore, GetUpgradeModules()
                        .Where(module => module != null && ReferenceEquals(module.ParentCoreComponent, mainCore)))
                        .ToArray()
                    : Array.Empty<UpgradeModuleComponent>()
            };
            _allowedUpgradeModules = resolved;
            return resolved;
        }

        private static IEnumerable<UpgradeModuleComponent> GetAllowedUpgradeModulesForCore(ShipCore shipCore,
            IEnumerable<UpgradeModuleComponent> modules)
        {
            if (shipCore == null || modules == null) yield break;

            foreach (var definitionGroup in modules
                         .Where(module => module != null)
                         .GroupBy(module => shipCore.GetUpgradeModuleAllowanceKey(module.UniqueName, module.TypeId, module.SubtypeId),
                             StringComparer.OrdinalIgnoreCase))
            {
                var firstModule = definitionGroup.FirstOrDefault();
                if (firstModule == null) continue;

                int maxAllowed;
                if (!shipCore.TryGetAllowedUpgradeModuleCount(firstModule.UniqueName, firstModule.TypeId, firstModule.SubtypeId,
                        out maxAllowed) ||
                    maxAllowed <= 0)
                    continue;

                foreach (var module in definitionGroup.OrderBy(module => module.ModuleBlock.EntityId).Take(maxAllowed))
                    yield return module;
            }
        }

        internal void OnUpgradeModulesChanged(bool rebuildConnectorLimits = false)
        {
            if (!Session.IsServer) return;
            if (_closing || _refreshingUpgradeModules || IsInitializingGrids) return;
            IncrementLimitGeneration();
            InvalidateGameThreadStateCache(true);
            InvalidateModifierStateCache();

            if (!Session.IsGameThread)
            {
                MyAPIGateway.Utilities.InvokeOnGameThread(() => OnUpgradeModulesChanged(rebuildConnectorLimits));
                return;
            }

            InvalidateSpeedStateCache();
            _refreshingUpgradeModules = true;
            try
            {
                RefreshGroupStateAndEnforce(rebuildConnectorLimits);
            }
            finally
            {
                _refreshingUpgradeModules = false;
                Session.MarkRuntimeStateDirty(this);
            }
        }

        private void RefreshGroupStateAndEnforce(bool rebuildConnectorLimits)
        {
            RefreshUpgradeModules();

            if (IsCoreRecoveryGraceActive())
            {
                ClearCoreRecoveryGracePunishmentState();
                RefreshGridStateCache();
                RefreshNoCoreDirectionLockReferenceCache();
                DefenseValuesChanged();
                QueueRecalculateAllLimits(false, false, rebuildConnectorLimits);
                Utils.Log("RefreshGroupStateAndEnforce: skipped no-core enforcement during core recovery grace for group " +
                          GetGroupKey() + ".", 2);
                return;
            }

            if (Deactivated || IsIgnoredByAiOrFactionTagThreadSafe())
            {
                ClearDeactivatedLimitState();
                RefreshModifierStateCache();
                ApplyModifiers(Modifiers);
                DefenseValuesChanged();
                return;
            }

            RefreshMinimumBlocksLimitedBlockGateState();
            RefreshLimitedBlockPunishmentState();
            RefreshPunishmentState();
            RefreshGridStateCache();
            RefreshNoCoreDirectionLockReferenceCache();
            RefreshModifierStateCacheIfNeeded();
            ApplyModifiers(Modifiers);
            DefenseValuesChanged();

            if (IsLimitPunishmentDeferred())
            {
                QueueRecalculateAllLimits(false, false, rebuildConnectorLimits);
                return;
            }

            QueueRecalculateAllLimits(true, ShouldForceLimitedBlocksOff(), rebuildConnectorLimits);
        }

        private void RefreshUpgradeModules()
        {
            if (!HasUpgradeModules()) return;

            var modules = GetUpgradeModules().OrderBy(module => module.ModuleBlock.EntityId).ToList();
            foreach (var module in modules) module.RefreshParentCore();

            var invalidModules = new Dictionary<UpgradeModuleComponent, string>();
            var coredNotAllowedReason = "This upgrade module is not allowed for this core.";
            var coredOverflowReason = "This upgrade module exceeds the allowed amount for this core.";
            var noCoreNotAllowedReason = "This upgrade module is not allowed for this no-core profile.";
            var noCoreOverflowReason = "This upgrade module exceeds the allowed amount for this no-core profile.";

            if (MainCoreComponent != null)
                foreach (var module in modules.Where(module => module.ParentCoreComponent == null))
                    MarkInvalidUpgradeModule(invalidModules, module, coredNotAllowedReason);

            foreach (var perCoreModules in modules
                         .Where(module => module.ParentCoreComponent != null)
                         .GroupBy(module => module.ParentCoreComponent))
            {
                var core = perCoreModules.Key;
                var shipCore = Session.Config.GetShipCoreByTypeId(core.SubtypeId);
                if (shipCore == null)
                {
                    foreach (var module in perCoreModules)
                        MarkInvalidUpgradeModule(invalidModules, module, coredNotAllowedReason);
                    continue;
                }

                foreach (var definitionGroup in perCoreModules.GroupBy(
                             module => shipCore.GetUpgradeModuleAllowanceKey(module.UniqueName, module.TypeId, module.SubtypeId),
                             StringComparer.OrdinalIgnoreCase))
                {
                    var firstModule = definitionGroup.FirstOrDefault();
                    if (firstModule == null) continue;

                    int maxAllowed;
                    if (!shipCore.TryGetAllowedUpgradeModuleCount(firstModule.UniqueName, firstModule.TypeId, firstModule.SubtypeId,
                            out maxAllowed) ||
                        maxAllowed <= 0)
                    {
                        foreach (var module in definitionGroup)
                            MarkInvalidUpgradeModule(invalidModules, module, coredNotAllowedReason);
                        continue;
                    }

                    var overflow = definitionGroup
                        .OrderBy(module => module.ModuleBlock.EntityId)
                        .Skip(maxAllowed);
                    foreach (var module in overflow)
                        MarkInvalidUpgradeModule(invalidModules, module, coredOverflowReason);
                }
            }

            if (!Deactivated && MainCoreComponent == null &&
                Session.Config != null && Session.Config.AllowUnattachedUpgradeModules)
            {
                var noCoreConfig = ShipCore;
                foreach (var definitionGroup in modules
                             .Where(module => module.ParentCoreComponent == null)
                             .GroupBy(module => noCoreConfig == null
                                     ? module.DefinitionId
                                     : noCoreConfig.GetUpgradeModuleAllowanceKey(module.UniqueName, module.TypeId, module.SubtypeId),
                                 StringComparer.OrdinalIgnoreCase))
                {
                    var firstModule = definitionGroup.FirstOrDefault();
                    if (firstModule == null) continue;

                    int maxAllowed;
                    if (noCoreConfig == null ||
                        !noCoreConfig.TryGetAllowedUpgradeModuleCount(firstModule.UniqueName, firstModule.TypeId, firstModule.SubtypeId,
                            out maxAllowed) ||
                        maxAllowed <= 0)
                    {
                        foreach (var module in definitionGroup)
                            MarkInvalidUpgradeModule(invalidModules, module, noCoreNotAllowedReason);
                        continue;
                    }

                    var overflow = definitionGroup
                        .OrderBy(module => module.ModuleBlock.EntityId)
                        .Skip(maxAllowed);
                    foreach (var module in overflow)
                        MarkInvalidUpgradeModule(invalidModules, module, noCoreOverflowReason);
                }
            }

            foreach (var invalidModule in invalidModules)
                invalidModule.Key.RemoveInvalidModule(invalidModule.Value);
        }
    }
}
