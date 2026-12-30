using StardewValley;

namespace DedicatedServer.HostAutomatorStages
{
    internal class TransitionFestivalEndBehaviorLink : BehaviorLink
    {
        public TransitionFestivalEndBehaviorLink(BehaviorLink next = null) : base(next)
        {
        }

        public override void Process(BehaviorState state)
        {
            if (Game1.CurrentEvent is { isFestival: true } festival && Utils.Festivals.ShouldLeave(state.GetNumOtherPlayers()))
            {
                // With no farmhands the normal exit prompt would wait for a local player.
                if (state.GetNumOtherPlayers() == 0)
                    festival.forceEndFestival(Game1.player);
                else
                    festival.TryStartEndFestivalDialogue(Game1.player);
                return;
            }
            processNext(state);
        }
    }
}
