using StardewValley;
using StardewValley.Menus;

namespace DedicatedServer.HostAutomatorStages
{
    internal class WaitForWorldBehaviorLink : BehaviorLink
    {
        public WaitForWorldBehaviorLink(BehaviorLink next = null) : base(next)
        {
        }

        public override void Process(BehaviorState state)
        {
            if (BehaviorState.ChangingDay || BehaviorState.ChangingLocation || Game1.currentLocation == null
                || Game1.currentMinigame != null
                || Game1.player.passedOut || Game1.player.FarmerSprite.isPassingOut()
                || ((Game1.eventUp || Game1.CurrentEvent != null) && !Game1.isFestival()))
                return;

            if (Game1.activeClickableMenu is ReadyCheckDialog dialog)
            {
                // Only withdraw from our own pending check. Locked checks finish in the game's update.
                if (dialog.isCancelable() && !Game1.netReady.IsReady(dialog.checkName))
                {
                    int players = state.GetNumOtherPlayers();
                    switch (dialog.checkName)
                    {
                        case "sleep" when !state.ShouldSleep():
                            dialog.cancel();
                            Game1.player.isInBed.Value = false;
                            Game1.player.sleptInTemporaryBed.Value = false;
                            state.CancelSleep();
                            break;
                        case "festivalStart" when !Utils.Festivals.ShouldAttend(players):
                        case "festivalEnd" when !Utils.Festivals.ShouldLeave(players):
                            dialog.cancel();
                            break;
                    }
                }
                return;
            }

            if (Game1.activeClickableMenu == null && !Game1.dialogueUp && !Game1.netReady.IsReady("sleep"))
                processNext(state);
        }
    }
}
