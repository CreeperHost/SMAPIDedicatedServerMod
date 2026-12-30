using DedicatedServer.Chat;
using DedicatedServer.Config;
using StardewModdingAPI;

namespace DedicatedServer.HostAutomatorStages
{
    internal class BehaviorChain
    {
        private readonly BehaviorLink head;

        public BehaviorChain(IModHelper helper, IMonitor monitor, ModConfig config, EventDrivenChatBox chatBox)
        {
            var chain = new BehaviorLink[] {
                new UpdateStateBehaviorLink(),
                new ProcessPauseBehaviorLink(),
                new ProcessWaitTicksBehaviorLink(),
                new SkipEventsBehaviorLink(),
                // Overnight events, level-ups and shipping need input even while newDaySync is active.
                new ProcessDialogueBehaviorLink(config, helper.Reflection),
                new SkipShippingMenuBehaviorLink(),
                // Everything below this point requires an idle host or its own ready check.
                new WaitForWorldBehaviorLink(),
                new TransitionFestivalEndBehaviorLink(),
                new ProcessFestivalChatBoxBehaviorLink(),
                new TransitionFestivalAttendanceBehaviorLink(),
                new TransitionSleepBehaviorLink(),
                new ProcessMorningBehaviorLink(),
                new CheckForParsnipSeedsBehaviorLink(),
                new ExitFarmHouseBehaviorLink(),
                new GetFishingRodBehaviorLink(),
                new UnlockCommunityCenterBehaviorLink(),
                new PurchaseJojaMembershipBehaviorLink(config),
                new EndCommunityCenterBehaviorLink()
            };
            for (int i = 0; i < chain.Length - 1; i++)
            {
                chain[i].SetNext(chain[i + 1]);
            }
            head = chain[0];
        }

        public void Process(BehaviorState state)
        {
            head.Process(state);
        }
    }
}
