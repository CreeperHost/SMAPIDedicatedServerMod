using System;
using System.Linq;
using DedicatedServer.Chat;
using DedicatedServer.Config;
using DedicatedServer.HostAutomatorStages;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Locations;
using StardewValley.Menus;
using Xunit;

namespace DedicatedServer.Tests;

// One collection because the game API uses static state.
public partial class HostAutomationTests : IDisposable
{
    private readonly IModHelper helper = new();
    private readonly ModConfig config = new();
    private readonly EventDrivenChatBox chat = new();
    private readonly AutomatedHost host;

    public HostAutomationTests()
    {
        Game1.Reset();
        Connect(1);
        Connect(2);
        host = new AutomatedHost(helper, log, config, chat);
        // StartFarmStage forwards the day after starting automation on a new farm.
        helper.Events.GameLoop.DayStarted += (_, _) => host.OnDayStarted();
        host.Enable();
        Tick(65);
    }

    public void Dispose() => host.Disable();
    private static void Connect(long id) => Game1.otherFarmers[id] = new Farmer { UniqueMultiplayerID = id };
    private void Vote(long id) => chat.receiveChatMessage(id, 0, LocalizedContentManager.LanguageCode.en, "start");

    private void Tick(int count = 1)
    {
        for (int i = 0; i < count; i++)
            helper.Tick();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(7)]
    public void RepeatedOvernightsAcrossFourSeasons(int players)
    {
        var random = new Random(42);
        var seasons = new[] { "spring", "summer", "fall", "winter" };
        int opened = 0;
        for (int day = 0; day < 112; day++)
        {
            Game1.otherFarmers.Clear();
            for (int i = 1; i <= players; i++)
                Connect(i);
            Game1.currentSeason = seasons[day / 28];
            Game1.dayOfMonth = day % 28 + 1;
            Game1.timeOfDay = day % 3 == 0 ? 2530 : 2200;
            Game1.netReady.Counts["sleep"] = players;
            Tick(80);
            Assert.Equal("FarmHouse", Assert.Single(Game1.Warps));
            Game1.Warps.Clear();
            Game1.currentLocation = new FarmHouse();
            Game1.isWarping = false;
            Game1.locationRequest = null;
            Tick(90);
            Assert.Equal("sleep", Assert.IsType<ReadyCheckDialog>(Game1.activeClickableMenu).checkName);
            Game1.activeClickableMenu = null;
            Game1.netReady.Finished.Add("sleep");
            Game1.newDay = Game1.newDaySync.Active = true;
            Tick(random.Next(40, 200));
            Assert.Equal(day + 1, Game1.SleepRequests);
            Game1.netReady = new ReadyChecks();
            Game1.newDay = false;
            Game1.showingEndOfNightStuff = true;
            Game1.timeOfDay = 600;
            bool disconnectAll = day % 4 < 2;
            if (disconnectAll)
                Game1.otherFarmers.Clear();
            else if (players > 1)
                Game1.otherFarmers[1].Leaving = true;

            if (day % 2 == 0)
            {
                var shipping = new ShippingMenu();
                Game1.activeClickableMenu = shipping;
                Tick();
                Assert.True(shipping.Clicked);
            }
            else
            {
                Game1.activeClickableMenu = new SaveGameMenu();
                Tick(10);
                Assert.IsType<SaveGameMenu>(Game1.activeClickableMenu);
                Game1.activeClickableMenu = null;
            }
            Game1.mailbox.Add(new LetterViewerMenu { OnExit = () => opened++ });
            helper.StartDay();
            Tick(random.Next(1, 600));
            Assert.False(Game1.netWorldState.Value.IsPaused);
            Assert.Equal(day, opened);
            Assert.Empty(Game1.Warps);

            Game1.activeClickableMenu = null;
            Game1.newDaySync.Active = Game1.showingEndOfNightStuff = false;
            Tick();
            Assert.Equal(disconnectAll, Game1.netWorldState.Value.IsPaused);
            if (disconnectAll)
                Connect(1);
            Tick(90);
            Assert.Equal(day + 1, opened);
            Assert.Equal("Farm", Assert.Single(Game1.Warps));
            Game1.Warps.Clear();
            Game1.currentLocation = Game1.Farm;
            Game1.isWarping = false;
            Game1.locationRequest = null;
            Tick(90);
        }
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(true, 120)]
    [InlineData(true, 1800)]
    [InlineData(false, 1800)]
    public void MorningWorkWaitsForWakeupEvenAfterDayStarted(bool shipped, int delay)
    {
        Game1.currentLocation = new FarmHouse();
        Game1.Farm.buildings.Add(new Building(new Cabin { upgradeLevel = 2 }));
        Game1.netWorldState.Value.MuseumPieces = new int[60];
        var letter = new LetterViewerMenu();
        Game1.mailbox.Add(letter);
        Game1.newDaySync.Active = Game1.showingEndOfNightStuff = true;
        IClickableMenu menu = shipped ? new ShippingMenu() : new SaveGameMenu();
        Game1.activeClickableMenu = menu;
        if (shipped)
        {
            Tick();
            Assert.True(((ShippingMenu)menu).Clicked);
        }
        helper.StartDay();
        Tick(delay);
        Assert.Same(menu, Game1.activeClickableMenu);
        Game1.activeClickableMenu = null;
        Tick(100);
        Game1.showingEndOfNightStuff = false;
        Tick(100);
        Game1.newDaySync.Active = false;
        Game1.globalFade = true;
        Tick(100);
        Assert.Same(letter, Assert.Single(Game1.mailbox));
        Assert.Equal(0, Game1.player.HouseUpgradeLevel);
        Assert.Empty(Game1.player.eventsSeen);
        Assert.Empty(Game1.Warps);

        Game1.globalFade = false;
        Tick(6);
        Assert.Empty(Game1.mailbox);
        Assert.Equal(2, Game1.player.HouseUpgradeLevel);
        Assert.Contains("295672", Game1.player.eventsSeen);
        Assert.Equal("Farm", Assert.Single(Game1.Warps));
    }

    [Fact]
    public void MorningWaitsForFadeAndPlayerControlAfterOvernightSyncEnds()
    {
        log.Messages.Clear(); // Exclude the initial morning completed during test setup.
        Game1.currentLocation = new FarmHouse();
        Game1.mailbox.Add(new LetterViewerMenu());
        helper.StartDay();
        Game1.Fading = true;
        Tick(100);
        Assert.Single(Game1.mailbox);
        Assert.Empty(Game1.Warps);

        Game1.Fading = false;
        Context.IsPlayerFree = false;
        Tick(100);
        Assert.Single(Game1.mailbox);
        Assert.Empty(Game1.Warps);

        Context.IsPlayerFree = true;
        Tick(10);
        Assert.Empty(Game1.mailbox);
        Assert.Equal("Farm", Assert.Single(Game1.Warps));
        Assert.Single(log.Messages, message => message.Contains("finished morning chores"));
    }

    [Fact]
    public void EmptyMailboxNeverOpensTheNoMailDialogue()
    {
        helper.StartDay();
        Game1.currentLocation = new FarmHouse();
        Game1.showingEndOfNightStuff = true;
        Game1.activeClickableMenu = new ShippingMenu();
        Tick(180);
        Assert.IsType<ShippingMenu>(Game1.activeClickableMenu);
        Game1.activeClickableMenu = null;
        Game1.showingEndOfNightStuff = false;
        Tick(10);
        Assert.Null(Game1.activeClickableMenu);
        Assert.Equal("Farm", Assert.Single(Game1.Warps));
    }

    [Fact]
    public void LastDisconnectAllowsNightToFinishThenPausesUntilRejoin()
    {
        Game1.newDay = Game1.newDaySync.Active = true;
        Game1.otherFarmers[1].Leaving = true;
        Game1.otherFarmers.Remove(2);
        Game1.timeOfDay = 2530;
        Tick(100);
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Assert.Empty(Game1.Warps);

        Game1.newDay = false;
        Game1.timeOfDay = 600;
        Game1.showingEndOfNightStuff = true;
        var level = new LevelUpMenu();
        Game1.activeClickableMenu = level;
        Tick();
        Assert.Equal(1, level.OrdinaryLevels);
        var shipping = new ShippingMenu();
        Game1.activeClickableMenu = shipping;
        Tick();
        Assert.True(shipping.Clicked);
        helper.StartDay();
        Tick(200);
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Game1.activeClickableMenu = null;
        Game1.newDaySync.Active = Game1.showingEndOfNightStuff = false;
        Tick();
        Assert.True(Game1.netWorldState.Value.IsPaused);
        Connect(2);
        Tick();
        Assert.False(Game1.netWorldState.Value.IsPaused);
    }

    [Fact]
    public void QueuedWeddingPreventsPausingAnEmptyFarmUntilTheWeddingEnds()
    {
        Game1.otherFarmers.Clear();
        Tick();
        Assert.True(Game1.netWorldState.Value.IsPaused);
        Game1.weddingsToday.Add(1);
        Tick(120);
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Game1.weddingsToday.Clear();
        Game1.CurrentEvent = new Event { isWedding = true };
        Tick(120);
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Game1.CurrentEvent = null;
        Tick();
        Assert.True(Game1.netWorldState.Value.IsPaused);
    }

    [Fact]
    public void OneRemainingPlayerKeepsClockRunningAndManualPauseIsRespected()
    {
        Game1.otherFarmers.Remove(1);
        Tick();
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Game1.netWorldState.Value.IsPaused = true;
        Connect(1);
        Tick();
        Assert.True(Game1.netWorldState.Value.IsPaused);
    }

    [Theory]
    [InlineData(2520, 2)]
    [InlineData(2530, 0)]
    [InlineData(2600, 0)]
    public void AcceptedSleepNeverReentersDuringFade(int time, int ready)
    {
        Game1.currentLocation = new FarmHouse();
        Game1.timeOfDay = time;
        Game1.netReady.Counts["sleep"] = ready;
        Tick();
        Assert.IsType<ReadyCheckDialog>(Game1.activeClickableMenu);
        Game1.netReady.Finished.Add("sleep");
        Game1.activeClickableMenu = null;
        Tick(120);
        Game1.newDay = Game1.newDaySync.Active = true;
        Game1.netReady = new ReadyChecks();
        Tick(600);
        Game1.newDay = false;
        Tick(600);
        Assert.Equal(1, Game1.SleepRequests);
        Assert.Empty(Game1.Warps);
    }

    [Fact]
    public void SleepCancellationWithdrawsOnlyWhenUnlockedAndAllowsRetry()
    {
        Game1.currentLocation = new FarmHouse();
        Game1.netReady.Counts["sleep"] = 2;
        Tick();
        var dialog = Assert.IsType<ReadyCheckDialog>(Game1.activeClickableMenu);
        dialog.Locked = true;
        Game1.netReady.Counts["sleep"]--;
        Tick(100);
        Assert.Same(dialog, Game1.activeClickableMenu);
        dialog.Locked = false;
        Tick();
        Assert.Null(Game1.activeClickableMenu);
        Assert.False(Game1.player.isInBed.Value);
        Assert.False(Game1.player.sleptInTemporaryBed.Value);
        Game1.netReady.Counts["sleep"] = 2;
        Tick(20);
        Assert.Equal(2, Game1.SleepRequests);
    }

    [Fact]
    public void ForcedPassOutAndUnrelatedMenusAreNeverReplaced()
    {
        Game1.timeOfDay = 2600;
        Game1.player.PassingOut = true;
        Tick(120);
        Game1.player.PassingOut = false;
        Game1.player.passedOut = true;
        Tick(120);
        Game1.player.passedOut = false;
        foreach (var menu in new IClickableMenu[] { new ReadyCheckDialog("sleep") { Locked = true },
                     new ReadyCheckDialog("other"), new LetterViewerMenu(), new ItemGrabMenu { source = 1 } })
        {
            Game1.activeClickableMenu = menu;
            Tick(180);
            Assert.Same(menu, Game1.activeClickableMenu);
        }
        Assert.Empty(Game1.Warps);
        Assert.Equal(0, Game1.SleepRequests);
    }

    [Fact]
    public void SleepWaitsForDialoguesMinigamesAndLocationChanges()
    {
        Game1.timeOfDay = 2530;
        Game1.dialogueUp = true;
        Tick(120);
        Game1.dialogueUp = false;
        Game1.currentMinigame = new object();
        Tick(120);
        Game1.currentMinigame = null;
        Game1.currentLocation = null;
        Tick(120);
        Game1.eventUp = true;
        Game1.currentLocation = Game1.Farm;
        Tick(120);
        Assert.Empty(Game1.Warps);
        Game1.eventUp = false;
        Tick();
        Assert.Equal("FarmHouse", Assert.Single(Game1.Warps));
    }

    [Fact]
    public void WarpsCannotOverlapEvenWhenTheOriginalWaitExpires()
    {
        Game1.timeOfDay = 2530;
        Tick(180);
        Assert.Equal("FarmHouse", Assert.Single(Game1.Warps));
        Game1.isWarping = false;
        Tick(180);
        Game1.locationRequest = null;
        Game1.fadeToBlack = true;
        Tick(180);
        Assert.Single(Game1.Warps);
        Game1.fadeToBlack = false;
        Game1.currentLocation = new FarmHouse();
        Tick(90);
        Assert.Equal(1, Game1.SleepRequests);
    }

    [Fact]
    public void ConsecutiveMorningsCloseEveryLetterOnceAndRetainOverflow()
    {
        int accepted = 0;
        var attachment = new Item();
        var overflow = new ItemGrabMenu { source = ItemGrabMenu.source_overflow };
        overflow.actualInventory.Add(attachment);
        for (int day = 0; day < 3; day++)
        {
            helper.StartDay();
            for (int i = 0; i < 12; i++)
                Game1.mailbox.Add(new LetterViewerMenu { OnExit = () => accepted++ });
            if (day == 0)
                Game1.mailbox[1].OnExit += () => Game1.activeClickableMenu = overflow;
            Tick(150);
            Assert.Empty(Game1.mailbox);
            Assert.Null(Game1.activeClickableMenu);
            Assert.Equal((day + 1) * 12, accepted);
        }
        Assert.Same(attachment, Assert.Single(Game1.player.team.returnedDonations));
        Assert.True(Game1.player.team.newLostAndFoundItems.Value);
        Assert.Empty(overflow.actualInventory);
    }

    [Theory]
    [InlineData(24, 25, -1, 24)]
    [InlineData(26, 27, 24, 26)]
    [InlineData(28, 29, 25, 28)]
    [InlineData(24, 25, 25, -1)]
    public void ProfessionUsesOfferedBranchAndNeverGrantsTwice(int left, int right, int existing, int grant)
    {
        if (existing >= 0) Game1.player.professions.Add(existing);
        var level = new LevelUpMenu { isProfessionChooser = true };
        Game1.activeClickableMenu = level;
        Game1.newDaySync.Active = true;
        Tick(10);
        Assert.True(level.isActive);
        level.SetChoices(left, right);
        Tick(30);
        Assert.False(level.isActive);
        Assert.Equal(1, level.Removed);
        Assert.Equal(0, level.OrdinaryLevels);
        if (grant >= 0)
        {
            Assert.Equal(grant, Assert.Single(level.Perks));
            Assert.Contains(grant, Game1.player.professions);
        }
        else
        {
            Assert.Empty(level.Perks);
            Assert.Equal(existing, Assert.Single(Game1.player.professions));
        }
    }

    [Theory]
    [InlineData("pet", true, 0, "Stella")]
    [InlineData("pet", false, 1, "Generated")]
    [InlineData("unrelated", true, 1, "Generated")]
    [InlineData("cave", true, 1, "Generated")]
    public void OnlyPetAdoptionUsesPetSettings(string key, bool accept, int response, string name)
    {
        config.AcceptPet = accept;
        config.MushroomsOrBats = "bats";
        Game1.eventUp = true;
        Game1.CurrentEvent = new Event { id = "897405", skippable = true };
        Game1.currentLocation.lastQuestionKey = key;
        var naming = new NamingMenu();
        var question = new DialogueBox
        {
            responses = key == "cave" ? new[] { new Response("Mushrooms"), new Response("Bats") }
                : new[] { new Response("Yes"), new Response("No") },
            OnExit = () => Game1.activeClickableMenu = naming
        };
        Game1.activeClickableMenu = question;
        Tick(20);
        Assert.Equal(response, question.selectedResponse);
        Assert.Equal(name, naming.Text);
        Assert.Null(Game1.activeClickableMenu);
    }

    [Fact]
    public void FarmEventCanCompleteWithoutFarmhandsOrPetAnswers()
    {
        Game1.otherFarmers.Clear();
        Game1.farmEvent = new object();
        Game1.currentLocation.lastQuestionKey = "pet";
        Game1.currentLocation.afterQuestion = new object();
        var question = new DialogueBox { responses = new[] { new Response("Yes"), new Response("Not") } };
        Game1.activeClickableMenu = question;
        Tick();
        Assert.Equal(1, question.selectedResponse);
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Game1.farmEvent = null;
        Game1.CurrentEvent = new Event { isWedding = true, skippable = true };
        Tick();
        Assert.Null(Game1.CurrentEvent);
        Tick();
        Assert.True(Game1.netWorldState.Value.IsPaused);
    }

    [Theory]
    [InlineData(13, "Town", 850, false)]
    [InlineData(13, "Town", 900, true)]
    [InlineData(13, "Town", 1350, true)]
    [InlineData(13, "Town", 1400, false)]
    [InlineData(13, "Beach", 1000, false)]
    [InlineData(14, "Town", 1000, false)]
    public void FestivalEntryRequiresValidDataAndAnOpenVenue(int day, string place, int time, bool open)
    {
        Game1.dayOfMonth = day;
        Game1.whereIsTodaysFest = place;
        Game1.weatherIcon = 1;
        Game1.timeOfDay = time;
        Game1.netReady.Counts["festivalStart"] = 2;
        Tick();
        if (open)
            Assert.Equal("festivalStart", Assert.IsType<ReadyCheckDialog>(Game1.activeClickableMenu).checkName);
        else
            Assert.Null(Game1.activeClickableMenu);
    }

    [Fact]
    public void FestivalEntryCancellationAndVotingRequireTheActualEvent()
    {
        Game1.dayOfMonth = 13;
        Game1.weatherIcon = 1;
        Game1.whereIsTodaysFest = "Town";
        Game1.timeOfDay = 1000;
        Game1.netReady.Counts["festivalStart"] = 2;
        var other = new ReadyCheckDialog("other");
        Game1.activeClickableMenu = other;
        Tick();
        Assert.Same(other, Game1.activeClickableMenu);
        Game1.activeClickableMenu = null;
        Tick();
        Assert.Equal("festivalStart", Assert.IsType<ReadyCheckDialog>(Game1.activeClickableMenu).checkName);
        Game1.netReady.Counts["festivalStart"]--;
        Tick();
        Assert.Null(Game1.activeClickableMenu);
        Game1.netReady.Counts["festivalStart"] = 2;
        Tick();
        Game1.netReady.Finished.Add("festivalStart");
        Game1.activeClickableMenu = null;
        Game1.isWarping = true;
        Tick();
        Vote(1);
        Vote(2);
        Assert.Empty(chat.Messages);
        Game1.isWarping = false;
        var festival = new Event { isFestival = true, skippable = true, id = "festival_spring13" };
        Game1.CurrentEvent = festival;
        Tick();
        Assert.Single(chat.Messages);
        Vote(1);
        Tick();
        Assert.Equal(0, festival.Starts);
        Assert.Equal("1 / 2 votes cast.", chat.Messages.Last());
        Vote(2);
        Tick(10);
        Assert.Equal(1, festival.Starts);
        Assert.Equal("2 / 2 votes cast. Starting the festival event...", chat.Messages.Last());
        Game1.netReady.Counts["festivalEnd"] = 2;
        Tick();
        var exit = Assert.IsType<ReadyCheckDialog>(Game1.activeClickableMenu);
        Assert.Equal("festivalEnd", exit.checkName);
        exit.Locked = true;
        Game1.netReady.Counts["festivalEnd"]--;
        Tick(100);
        Assert.Same(exit, Game1.activeClickableMenu);
        exit.Locked = false;
        Tick();
        Assert.Null(Game1.activeClickableMenu);
    }

    [Theory]
    [InlineData("fall27")]
    [InlineData("winter25")]
    public void NoVoteFestivalsCanEndAfterEveryoneDisconnects(string id)
    {
        var festival = new Event { isFestival = true, id = "festival_" + id };
        Game1.CurrentEvent = festival;
        Tick();
        Assert.Empty(chat.Messages);
        Game1.otherFarmers.Clear();
        Tick();
        Assert.Equal(1, festival.Exits);
        Tick();
        Assert.True(Game1.netWorldState.Value.IsPaused);
    }

    [Fact]
    public void DisabledHostIgnoresFutureTicksAndDayChanges()
    {
        host.Disable();
        Game1.timeOfDay = 2530;
        helper.StartDay();
        Tick(200);
        Assert.Empty(Game1.Warps);
    }

    [Fact]
    public void VotesDuringWarpOrAfterAnEventCannotStartAnotherFestival()
    {
        Game1.CurrentEvent = new Event { isFestival = true, id = "festival_summer11" };
        Game1.currentSeason = "summer";
        Game1.dayOfMonth = 11;
        Game1.player.team.luauIngredients.Add(new Item());
        Tick();
        Vote(1);
        Game1.CurrentEvent = null;
        Game1.isWarping = true;
        Vote(2);
        Tick();
        Game1.isWarping = false;
        var next = new Event { isFestival = true, id = "festival_summer11" };
        Game1.CurrentEvent = next;
        Tick();
        Vote(2);
        Tick();
        Assert.Equal(0, next.Starts);
        Vote(1);
        Tick(20);
        Assert.Equal(1, next.Starts);
        Assert.Equal(2, Game1.player.team.luauIngredients.Count);
    }
}
