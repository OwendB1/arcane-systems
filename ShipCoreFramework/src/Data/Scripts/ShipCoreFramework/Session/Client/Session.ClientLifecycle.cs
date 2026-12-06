using System;
using Sandbox.ModAPI;

namespace ShipCoreFramework
{
    public partial class Session
    {
        private static void LoadClientData()
        {
            try
            {
                ApplyHighResolutionLcdDefinitions();
            }
            catch (Exception e)
            {
                Utils.Log("High-resolution LCD setup skipped: " + e.Message, 1);
            }

            MyAPIGateway.Utilities.MessageEnteredSender += Commands.OnChatCommand;
            WcRadarTags.Load();
        }

        private static void UnloadClientData()
        {
            MyAPIGateway.Utilities.MessageEnteredSender -= Commands.OnChatCommand;
            WcRadarTags.Unload();
            ResetTerminalGridCloseGuard();
            RevertHighResolutionLcdDefinitions();
            CoreTerminalControls.Unregister();
            RuntimeStateStore.Clear();
        }
    }
}
