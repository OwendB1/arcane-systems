using Sandbox.ModAPI;
using VRage.Game.ModAPI;

namespace ArcanePower
{
    // Detailed terminal info is local text that rebuilds a full status report.
    // While a terminal screen is open it refreshes at the caller's rate. With
    // no terminal open (dedicated servers, players flying) only programmable
    // blocks can read it, so it refreshes at most every two seconds per block.
    internal static class TerminalInfo
    {
        private const int ClosedInterval = 120;

        internal static void Refresh(IMyTerminalBlock block, ref int refreshedAt)
        {
            if (block == null || block.Closed || MyAPIGateway.Session == null) return;
            if (!TerminalOpen)
            {
                int now = MyAPIGateway.Session.GameplayFrameCounter;
                if (now - refreshedAt < ClosedInterval && now >= refreshedAt) return;
                refreshedAt = now;
            }
            block.RefreshCustomInfo();
        }

        private static bool TerminalOpen
        {
            get
            {
                return !MyAPIGateway.Utilities.IsDedicated && MyAPIGateway.Gui != null
                    && MyAPIGateway.Gui.GetCurrentScreen == MyTerminalPageEnum.ControlPanel;
            }
        }
    }
}
