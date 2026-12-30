using DedicatedServer.Chat;
using DedicatedServer.Config;
using StardewModdingAPI;
using StardewValley;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace DedicatedServer.HostAutomatorStages
{
    internal class BehaviorState
    {
        private const int startOfDayWaitTicks = 60;

        private int betweenEventsWaitTicks = 0;
        private int betweenDialoguesWaitTicks = 0;
        private int betweenShippingMenusWaitTicks = 0;
        private bool checkedForParsnipSeeds = false;
        private bool exitedFarmhouse = false;
        private int betweenTransitionSleepWaitTicks = 0;
        public bool MorningPending { get; set; } = true;

        // SMAPI can raise DayStarted while ShippingMenu is still waiting for the farmhands.
        public static bool ChangingDay => Game1.newDay || Game1.newDaySync.hasInstance()
            || Game1.showingEndOfNightStuff || Game1.farmEvent != null;

        public static bool MustFinishTransition => ChangingDay || Game1.isFestival()
            || Game1.CurrentEvent?.isWedding == true || Game1.weddingsToday.Count > 0;

        public static bool ChangingLocation => Game1.isWarping || Game1.locationRequest != null
            || Game1.fadeToBlack || Game1.globalFade;
        private int waitTicks = startOfDayWaitTicks;
        private int numFestivalStartVotes = 0;
        private int numFestivalStartVotesRequired = 0;
        private IDictionary<long, Farmer> otherPlayers = new Dictionary<long, Farmer>();
        private IMonitor monitor;
        private FestivalChatBox festivalChatBox;

        private readonly ModConfig config;

        public BehaviorState(IMonitor monitor, EventDrivenChatBox chatBox, ModConfig config)
        {
            this.monitor = monitor;
            this.config = config;
            festivalChatBox = new FestivalChatBox(chatBox, otherPlayers);
        }

        public bool ShouldSleep() => Utils.Sleeping.ShouldSleep(GetNumOtherPlayers(), config.Bedtime, MorningPending);

        public bool HasBetweenEventsWaitTicks()
        {
            return betweenEventsWaitTicks > 0;
        }
        public void DecrementBetweenEventsWaitTicks()
        {
            betweenEventsWaitTicks--;
        }
        public void SkipEvent()
        {
            betweenEventsWaitTicks = (int)(600 * 0.2);
        }
        public void ClearBetweenEventsWaitTicks()
        {
            betweenEventsWaitTicks = 0;
        }

        public bool HasBetweenDialoguesWaitTicks()
        {
            return betweenDialoguesWaitTicks > 0;
        }
        public void DecrementBetweenDialoguesWaitTicks()
        {
            betweenDialoguesWaitTicks--;
        }
        public void SkipDialogue()
        {
            betweenDialoguesWaitTicks = (int)(60 * 0.2);
        }
        public void ClearBetweenDialoguesWaitTicks()
        {
            betweenDialoguesWaitTicks = 0;
        }

        public bool HasBetweenShippingMenusWaitTicks()
        {
            return betweenShippingMenusWaitTicks > 0;
        }
        public void DecrementBetweenShippingMenusWaitTicks()
        {
            betweenShippingMenusWaitTicks--;
        }
        public void SkipShippingMenu()
        {
            betweenShippingMenusWaitTicks = 60;
        }
        public void ClearBetweenShippingMenusWaitTicks()
        {
            betweenShippingMenusWaitTicks = 0;
        }

        public bool HasCheckedForParsnipSeeds()
        {
            return checkedForParsnipSeeds;
        }
        public void CheckForParsnipSeeds()
        {
            checkedForParsnipSeeds = true;
        }

        public bool ExitedFarmhouse()
        {
            return exitedFarmhouse;
        }
        public void ExitFarmhouse()
        {
            exitedFarmhouse = true;
        }

        public bool HasBetweenTransitionSleepWaitTicks()
        {
            return betweenTransitionSleepWaitTicks > 0;
        }
        public void DecrementBetweenTransitionSleepWaitTicks()
        {
            betweenTransitionSleepWaitTicks--;
        }
        public void Sleep()
        {
            betweenTransitionSleepWaitTicks = (int)(60 * 0.2);
        }
        public void WarpToSleep()
        {
            betweenTransitionSleepWaitTicks = 60;
        }
        public void CancelSleep()
        {
            betweenTransitionSleepWaitTicks = (int)(60 * 0.2);
        }
        public void ClearBetweenTransitionSleepWaitTicks()
        {
            betweenTransitionSleepWaitTicks = 0;
        }

        public bool HasWaitTicks()
        {
            return waitTicks > 0;
        }
        public void SetWaitTicks(int waitTicks)
        {
            this.waitTicks = waitTicks;
        }
        public void DecrementWaitTicks()
        {
            waitTicks--;
        }
        public void ClearWaitTicks()
        {
            waitTicks = 0;
        }
        
        public Tuple<int, int> UpdateFestivalStartVotes()
        {
            if (festivalChatBox.IsEnabled())
            {
                int numFestivalStartVotes = festivalChatBox.NumVoted();
                if (numFestivalStartVotes != this.numFestivalStartVotes || otherPlayers.Count != numFestivalStartVotesRequired)
                {
                    this.numFestivalStartVotes = numFestivalStartVotes;
                    numFestivalStartVotesRequired = otherPlayers.Count;
                    return Tuple.Create(numFestivalStartVotes, numFestivalStartVotesRequired);
                }
            }
            return null;
        }

        public void EnableFestivalChatBox()
        {
            festivalChatBox.Enable();
            numFestivalStartVotes = 0;
            numFestivalStartVotesRequired = otherPlayers.Count;
        }
        public void DisableFestivalChatBox()
        {
            festivalChatBox.Disable();
        }
        public void SendChatMessage(string message)
        {
            festivalChatBox.SendChatMessage(message);
        }

        public int GetNumOtherPlayers()
        {
            return otherPlayers.Count;
        }
        public IDictionary<long, Farmer> GetOtherPlayers()
        {
            return otherPlayers;
        }
        public void UpdateOtherPlayers()
        {
            otherPlayers.Clear();
            foreach (var farmer in Game1.otherFarmers.Values)
            {
                if (!Game1.Multiplayer.isDisconnecting(farmer))
                {
                    otherPlayers.Add(farmer.UniqueMultiplayerID, farmer);
                }
            }
        }

        public void LogDebug(string s)
        {
            monitor.Log(s, LogLevel.Debug);
        }

        public void WarpToFarm()
        {
            var farm = Game1.getFarm();
            var entry = farm.GetMainFarmHouseEntry();
            // Keep the bot behind the farmhouse even on Meadowlands or after a move.
            Game1.warpFarmer(farm.NameOrUniqueName, entry.X, entry.Y - 5, 1);
        }

        public void NewDay()
        {
            DisableFestivalChatBox();
            betweenEventsWaitTicks = 0;
            betweenDialoguesWaitTicks = 0;
            betweenShippingMenusWaitTicks = 0;
            checkedForParsnipSeeds = false;
            exitedFarmhouse = false;
            betweenTransitionSleepWaitTicks = 0;
            MorningPending = true;
            waitTicks = startOfDayWaitTicks;
            numFestivalStartVotes = 0;
            numFestivalStartVotesRequired = otherPlayers.Count;
        }
    }
}
