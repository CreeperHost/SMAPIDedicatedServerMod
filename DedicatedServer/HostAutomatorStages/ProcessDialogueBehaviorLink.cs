using DedicatedServer.Config;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using System;
using System.Collections.Generic;

namespace DedicatedServer.HostAutomatorStages
{
    internal class ProcessDialogueBehaviorLink : BehaviorLink
    {
        private readonly ModConfig config;
        private readonly IReflectionHelper reflection;
        private NamingMenu petNamingMenu;

        public ProcessDialogueBehaviorLink(ModConfig config, IReflectionHelper reflection, BehaviorLink next = null) : base(next)
        {
            this.config = config;
            this.reflection = reflection;
        }

        public override void Process(BehaviorState state)
        {
            var menu = Game1.activeClickableMenu;
            if (menu != petNamingMenu)
                petNamingMenu = null;

            if (menu is not (DialogueBox or NamingMenu or LevelUpMenu or ItemGrabMenu { source: ItemGrabMenu.source_overflow }))
            {
                state.ClearBetweenDialoguesWaitTicks();
                processNext(state);
                return;
            }

            if (state.HasBetweenDialoguesWaitTicks())
            {
                state.DecrementBetweenDialoguesWaitTicks();
                return;
            }

            switch (menu)
            {
                case DialogueBox dialogue:
                    Respond(dialogue);
                    state.SkipDialogue();
                    break;
                case NamingMenu naming:
                    // Animal and child naming screens already have a game-generated name.
                    if (naming == petNamingMenu)
                        naming.textBox.Text = config.PetName;
                    naming.textBoxEnter(naming.textBox);
                    state.SkipDialogue();
                    break;
                case LevelUpMenu level:
                    FinishLevelUp(level);
                    break;
                case ItemGrabMenu overflow:
                    // Keep excess items accessible even if the unattended farmer's inventory is full.
                    var items = overflow.ItemsToGrabMenu.actualInventory;
                    foreach (Item item in items)
                    {
                        if (item != null)
                        {
                            Game1.player.team.returnedDonations.Add(item);
                            Game1.player.team.newLostAndFoundItems.Value = true;
                        }
                    }
                    items.Clear();
                    overflow.exitThisMenu(playSound: false);
                    break;
            }
        }

        private void Respond(DialogueBox dialogue)
        {
            bool adopting = false;
            if (dialogue.isQuestion)
            {
                if (dialogue.responses == null || dialogue.responses.Length == 0)
                    return;

                int Find(string key) => Array.FindIndex(dialogue.responses,
                    response => string.Equals(response.responseKey, key, StringComparison.OrdinalIgnoreCase));

                string question = Game1.eventUp && Game1.currentLocation.afterQuestion == null
                    ? Game1.currentLocation.lastQuestionKey : null;
                int choice;
                if (question == "cave")
                    choice = Find(config.MushroomsOrBats.Trim());
                else if (question == "pet")
                {
                    choice = Find(config.AcceptPet ? "Yes" : "No");
                    adopting = config.AcceptPet && choice >= 0;
                }
                else
                {
                    // Don't opt the host into unrelated yes/no decisions (e.g. having a baby).
                    choice = Find("No");
                    if (choice < 0)
                        choice = Find("Not");
                }
                dialogue.selectedResponse = Math.Max(0, choice);
            }

            dialogue.receiveLeftClick(0, 0);
            if (adopting && Game1.activeClickableMenu is NamingMenu naming)
                petNamingMenu = naming;
        }

        private void FinishLevelUp(LevelUpMenu level)
        {
            if (!level.isActive)
                return;
            if (!level.isProfessionChooser)
            {
                level.okButtonClicked();
                return;
            }

            // The game populates the valid pair on its first update, including the level 5 branch.
            // OK alone removes the pending level without granting a profession.
            if (!level.hasUpdatedProfessions)
                return;
            var choices = reflection.GetField<List<int>>(level, "professionsToChoose").GetValue();
            if (choices.Count == 0)
                return;
            if (!choices.Exists(Game1.player.professions.Contains))
            {
                Game1.player.professions.Add(choices[0]);
                level.getImmediateProfessionPerk(choices[0]);
            }
            level.isActive = false;
            level.informationUp = false;
            level.isProfessionChooser = false;
            level.RemoveLevelFromLevelList();
        }
    }
}
