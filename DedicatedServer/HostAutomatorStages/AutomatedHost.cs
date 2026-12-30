using DedicatedServer.Chat;
using DedicatedServer.Config;
using StardewModdingAPI;

namespace DedicatedServer.HostAutomatorStages
{
    internal class AutomatedHost
    {
        private readonly IModHelper helper;
        private readonly BehaviorChain behaviorChain;
        private readonly BehaviorState behaviorState;
        private bool enabled;

        public AutomatedHost(IModHelper helper, IMonitor monitor, ModConfig config, EventDrivenChatBox chatBox)
        {
            behaviorChain = new BehaviorChain(helper, monitor, config, chatBox);
            behaviorState = new BehaviorState(monitor, chatBox, config);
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
        }

        private void OnUpdate(object sender, StardewModdingAPI.Events.UpdateTickedEventArgs e)
        {
            if (!Context.IsWorldReady || !Context.IsMainPlayer)
                return;

            // The chain handles overnight menus before waiting for the morning to begin.
            behaviorChain.Process(behaviorState);
        }
    }
}
