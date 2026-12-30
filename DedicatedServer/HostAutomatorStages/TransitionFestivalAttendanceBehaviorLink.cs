using StardewValley;

namespace DedicatedServer.HostAutomatorStages
{
    internal class TransitionFestivalAttendanceBehaviorLink : BehaviorLink
    {
        public TransitionFestivalAttendanceBehaviorLink(BehaviorLink next = null) : base(next)
        {
        }

        public override void Process(BehaviorState state)
        {
            if (!Utils.Festivals.ShouldAttend(state.GetNumOtherPlayers()))
            {
                processNext(state);
                return;
            }

            // The public warp path creates the festivalStart check and handles cancellation.
            string destination = Game1.whereIsTodaysFest;
            int x = -1, y = -1;
            Utility.getDefaultWarpLocation(destination, ref x, ref y);
            Game1.warpFarmer(Game1.getLocationRequest(destination), x, y, Game1.player.FacingDirection);
        }
    }
}
