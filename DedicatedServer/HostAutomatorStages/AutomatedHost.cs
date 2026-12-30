using DedicatedServer.Chat;
using DedicatedServer.Config;
using StardewModdingAPI;
using StardewValley;

namespace DedicatedServer.HostAutomatorStages
{
    internal class AutomatedHost
    {
        private IModHelper helper;
        private BehaviorChain behaviorChain;
        private BehaviorState behaviorState;
        private readonly BehaviorLink overnightMenus;
        private bool morningChoresPending;
        private bool enabled;

        public AutomatedHost(IModHelper helper, IMonitor monitor, ModConfig config, EventDrivenChatBox chatBox)
        {
            behaviorChain = new BehaviorChain(helper, monitor, config, chatBox);
            behaviorState = new BehaviorState(monitor, chatBox);
            overnightMenus = new ProcessDialogueBehaviorLink(config, new SkipShippingMenuBehaviorLink());
            this.helper = helper;
        }

        public void Enable()
        {
            if (enabled)
                return;
            enabled = true;
            helper.Events.GameLoop.UpdateTicked += OnUpdate;
        }

        public void Disable()
        {
            enabled = false;
            helper.Events.GameLoop.UpdateTicked -= OnUpdate;
            behaviorState.DisableFestivalChatBox();
        }

        public void OnDayStarted()
        {
            behaviorState.NewDay();
            morningChoresPending = true;
        }

        private void OnUpdate(object sender, StardewModdingAPI.Events.UpdateTickedEventArgs e)
        {
            if (!Context.IsWorldReady || !Context.IsMainPlayer)
                return;

            // The sleep dialog closes before the fade. On shipping nights SMAPI can
            // also raise DayStarted before the shipping menu finishes the wake-up check.
            if (Game1.newDay || Game1.newDaySync.hasInstance() || Game1.showingEndOfNightStuff || Game1.farmEvent != null)
            {
                overnightMenus.Process(behaviorState);
                return;
            }

            if (morningChoresPending)
            {
                if (Game1.IsFading())
                    return;

                if (Context.IsPlayerFree)
                {
                    morningChoresPending = false;
                    behaviorState.LogDebug($"Host ready for morning chores on {Game1.currentSeason} {Game1.dayOfMonth}, year {Game1.year}.");
                    ReadyCheckHelper.RunMorningChores();
                }
            }
            behaviorChain.Process(behaviorState);
        }
    }
}
