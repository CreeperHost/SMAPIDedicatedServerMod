using DedicatedServer.HostAutomatorStages;
using StardewValley;

namespace DedicatedServer.Utils
{
    internal class Sleeping
    {
        public static bool ShouldSleep(int numOtherPlayers, int bedtime, bool morningPending)
        {
            if (numOtherPlayers == 0 || Game1.netReady.IsReady("sleep"))
                return false;
            // An early bedtime must not block morning mail or an evening festival.
            return ReadyCheckHelper.OthersReady("sleep", numOtherPlayers)
                || (!morningPending && Game1.timeOfDay >= bedtime && !Festivals.ShouldAttend(numOtherPlayers));
        }
    }
}
