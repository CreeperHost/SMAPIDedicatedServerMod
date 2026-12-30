using DedicatedServer.HostAutomatorStages;
using StardewValley;

namespace DedicatedServer.Utils
{
    internal class Festivals
    {
        public static bool ShouldAttend(int numOtherPlayers)
        {
            if (numOtherPlayers == 0 || !ReadyCheckHelper.OthersReady("festivalStart", numOtherPlayers)
                || Game1.whereIsTodaysFest == null || Game1.weatherIcon != 1 || !Utility.isFestivalDay())
                return false;

            // Match Event.tryToLoadFestival, which excludes the closing time.
            return Event.tryToLoadFestivalData(Game1.currentSeason + Game1.dayOfMonth, out _, out _,
                    out string location, out int start, out int end)
                && location == Game1.whereIsTodaysFest && Game1.timeOfDay >= start && Game1.timeOfDay < end;
        }

        public static bool ShouldLeave(int numOtherPlayers)
        {
            return Game1.isFestival() && ReadyCheckHelper.OthersReady("festivalEnd", numOtherPlayers);
        }
    }
}

