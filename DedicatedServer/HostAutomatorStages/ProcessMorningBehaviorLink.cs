using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using System.Linq;

namespace DedicatedServer.HostAutomatorStages
{
    internal class ProcessMorningBehaviorLink : BehaviorLink
    {
        public ProcessMorningBehaviorLink(BehaviorLink next = null) : base(next)
        {
        }

        public override void Process(BehaviorState state)
        {
            if (!state.MorningPending)
            {
                processNext(state);
                return;
            }

            if (Game1.IsFading() || !Context.IsPlayerFree)
                return;

            // The host's mail unlocks progression for farmhands. Closing each letter normally
            // accepts quests and collects attachments, which may open an overflow menu.
            if (Game1.mailbox.Count > 0)
            {
                Game1.getFarm().mailbox();
                if (Game1.activeClickableMenu is LetterViewerMenu letter)
                    letter.exitThisMenu(playSound: false);
                return;
            }

            state.MorningPending = false;
            if (!Game1.player.eventsSeen.Contains("295672") && Game1.netWorldState.Value.MuseumPieces.Count() >= 60)
                Game1.player.eventsSeen.Add("295672");

            int targetLevel = Game1.getFarm().buildings
                .Select(building => building.GetIndoors())
                .OfType<Cabin>()
                .Select(cabin => cabin.upgradeLevel)
                .DefaultIfEmpty(0)
                .Max();
            if (targetLevel > Game1.player.HouseUpgradeLevel)
            {
                Game1.player.HouseUpgradeLevel = targetLevel;
                Game1.player.performRenovation("FarmHouse");
            }
            state.LogDebug($"Host finished morning chores on {Game1.currentSeason} {Game1.dayOfMonth}, year {Game1.year}.");
        }
    }
}
