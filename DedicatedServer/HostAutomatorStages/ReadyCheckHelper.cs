using StardewValley;
using StardewValley.Menus;

namespace DedicatedServer.HostAutomatorStages
{
    internal static class ReadyCheckHelper
    {
        public static bool IsWaiting(string name)
        {
            return Game1.activeClickableMenu is ReadyCheckDialog dialog && dialog.checkName == name;
        }

        public static bool OthersReady(string name, int numOtherPlayers)
        {
            // A finished check retains its counts until FarmerTeam.NewDay resets it.
            return !Game1.netReady.IsReady(name)
                && Game1.netReady.GetNumberReady(name) == numOtherPlayers + (IsWaiting(name) ? 1 : 0);
        }
    }
}
