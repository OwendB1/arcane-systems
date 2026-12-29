using System;
using System.Linq;

namespace ShipCoreFramework
{
    public partial class ModConfig
    {
        internal const string DefaultUpgradeModuleTypeId = "UpgradeModule";

        internal ShipCore GetShipCoreByTypeId(string coreTypeId)
        {
            if (coreTypeId == string.Empty) return SelectedNoCore;
            // GroupComponent.ShipCore resolves through here several times per group per tick, from
            // the parallel batch as well, so this must not allocate a closure and an enumerator.
            for (int i = 0; i < ShipCores.Count; i++)
                if (ShipCores[i].SubtypeId == coreTypeId) return ShipCores[i];
            return SelectedNoCore;
        }

        internal ManifestCoreGroup GetManifestGroupByName(string groupName)
        {
            if (string.IsNullOrWhiteSpace(groupName))
                return null;

            return ManifestCoreGroups.FirstOrDefault(group =>
                group != null && group.Name.Equals(groupName, StringComparison.OrdinalIgnoreCase));
        }

        internal bool IsValidCoreType(string coreTypeId)
        {
            // Runs for every functional block on a new grid, so no closure and enumerator here either.
            for (int i = 0; i < ShipCores.Count; i++)
                if (ShipCores[i].SubtypeId == coreTypeId) return true;
            return SelectedNoCore != null && SelectedNoCore.SubtypeId == coreTypeId;
        }

        internal UpgradeModuleConfig GetUpgradeModuleByTypeId(string moduleSubtypeId)
        {
            return GetUpgradeModuleByExactDefinition(DefaultUpgradeModuleTypeId, moduleSubtypeId);
        }

        internal UpgradeModuleConfig GetUpgradeModuleByDefinition(string typeId, string subtypeId)
        {
            if (string.IsNullOrWhiteSpace(subtypeId)) return null;

            var normalizedTypeId = string.IsNullOrWhiteSpace(typeId) ? DefaultUpgradeModuleTypeId : typeId;
            return GetUpgradeModuleByExactDefinition(normalizedTypeId, subtypeId);
        }

        private UpgradeModuleConfig GetUpgradeModuleByExactDefinition(string typeId, string subtypeId)
        {
            if (string.IsNullOrWhiteSpace(typeId) || string.IsNullOrWhiteSpace(subtypeId)) return null;

            var definitionId = FormatBlockDefinitionId(typeId, subtypeId);
            return UpgradeModules.FirstOrDefault(module =>
                module != null &&
                FormatBlockDefinitionId(module.TypeId, module.SubtypeId).Equals(definitionId, StringComparison.OrdinalIgnoreCase));
        }

        internal bool IsTrackedUpgradeModuleType(string moduleTypeId)
        {
            return IsTrackedUpgradeModuleDefinition(DefaultUpgradeModuleTypeId, moduleTypeId);
        }

        internal bool IsTrackedUpgradeModuleDefinition(string typeId, string subtypeId)
        {
            if (string.IsNullOrWhiteSpace(typeId) || string.IsNullOrWhiteSpace(subtypeId)) return false;

            if (UpgradeModules.Count == 0 && _trackedUpgradeModuleBlockIds.Count == 0) return false;
            if (_trackedUpgradeModuleBlockIds.Count == 0 && UpgradeModules.Count > 0)
                RebuildTrackedUpgradeModuleBlockIds();

            return _trackedUpgradeModuleBlockIds.Contains(FormatBlockDefinitionId(typeId, subtypeId));
        }

        private void RebuildTrackedUpgradeModuleBlockIds()
        {
            _trackedUpgradeModuleBlockIds.Clear();
            foreach (var module in UpgradeModules.Where(module => module != null))
                _trackedUpgradeModuleBlockIds.Add(FormatBlockDefinitionId(module.TypeId, module.SubtypeId));
        }

        internal static string FormatBlockDefinitionId(string typeId, string subtypeId)
        {
            return NormalizeBlockTypeId(typeId) + "/" + (subtypeId ?? string.Empty).Trim();
        }

        internal static string NormalizeBlockTypeId(string typeId)
        {
            if (string.IsNullOrWhiteSpace(typeId)) return string.Empty;

            var normalized = typeId.Trim();
            const string objectBuilderPrefix = "MyObjectBuilder_";
            if (normalized.StartsWith(objectBuilderPrefix, StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring(objectBuilderPrefix.Length);

            return normalized;
        }
    }
}
