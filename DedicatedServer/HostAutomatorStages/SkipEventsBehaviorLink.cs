using StardewValley;

namespace DedicatedServer.HostAutomatorStages
{
    internal class SkipEventsBehaviorLink : BehaviorLink
    {
        public SkipEventsBehaviorLink(BehaviorLink next = null) : base(next)
        {
        }

        public override void Process(BehaviorState state)
        {
            // Skipping closes the active menu. The adoption events also choose a default pet on skip.
            if (!BehaviorState.ChangingDay && !BehaviorState.ChangingLocation && Game1.activeClickableMenu == null
                && Game1.currentMinigame == null
                && Game1.CurrentEvent is { skippable: true, skipped: false, isFestival: false } current
                && current.id != "897405" && current.id != "1590166")
            {
                if (state.HasBetweenEventsWaitTicks())
                {
                    state.DecrementBetweenEventsWaitTicks();
                }
                else
                {
                    current.skipped = true;
                    current.skipEvent();
                    Game1.freezeControls = false;
                    state.SkipEvent(); // Set up wait ticks to wait before trying to skip event again, and wait to anticipate another following event
                }
            } else
            {
                state.ClearBetweenEventsWaitTicks();
                processNext(state);
            }
        }
    }
}
