using Sandbox.ModAPI;
using VRage.Game.ModAPI;
using IMyShipConnector = Sandbox.ModAPI.IMyShipConnector;
using IMyShipMergeBlock = SpaceEngineers.Game.ModAPI.IMyShipMergeBlock;

namespace ShipCoreFramework
{
    internal partial class GridComponent
    {
        private void DetachAuthoritativeBlockEvents(IMySlimBlock block)
        {
            var fatBlock = block?.FatBlock;
            var functionalBlock = fatBlock as IMyFunctionalBlock;
            if (functionalBlock != null)
                functionalBlock.EnabledChanged -= FuncBlockOnEnabledChanged;

            var shipController = functionalBlock as IMyShipController;
            if (shipController != null)
                shipController.PropertiesChanged -= ShipControllerOnPropertiesChanged;

            var mergeBlock = fatBlock as IMyShipMergeBlock;
            if (mergeBlock != null)
                mergeBlock.MergeStateChanged -= MergeBlockOnStateChanged;

            var connector = fatBlock as IMyShipConnector;
            if (connector == null) return;

            connector.IsConnectedChanged -= ConnectorOnConnectionChanged;
            connector.AttachFinished -= ConnectorOnConnectionChanged;
            connector.DetachFinished -= ConnectorOnConnectionChanged;
        }

        private void CleanAuthoritativeState()
        {
            lock (_shipControllersLock)
                _shipControllers.Clear();
            _trackedConnectorIds.Clear();
            PublishLimitsSnapshot(null);

            foreach (var beaconComponent in BeaconDictionary.Values)
                beaconComponent.Clean();
            BeaconDictionary.Clear();

            // Cleared first: cleaning a module marks the group's module set as changed.
            var moduleComponents = GetUpgradeModuleComponentsCopy();
            _upgradeModuleDictionary.Clear();
            foreach (var moduleComponent in moduleComponents)
                moduleComponent.Clean();
        }
    }
}
