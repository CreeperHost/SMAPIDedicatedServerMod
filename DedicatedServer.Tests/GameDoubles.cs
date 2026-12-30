using System;
using System.Collections.Generic;
using System.Reflection;
using StardewValley.Buildings;
using StardewModdingAPI.Events;
using StardewValley.Locations;
using StardewValley.Menus;

// Only the host-facing API surface. Tests drive the game's menu changes and network
// acknowledgements explicitly, so a blocked host can't be hidden by a test timeout.
namespace StardewModdingAPI.Events
{
    internal class UpdateTickedEventArgs : EventArgs { }
    internal class DayStartedEventArgs : EventArgs { }
}

namespace StardewModdingAPI
{
    internal enum LogLevel { Debug, Info, Warn, Error }
    internal interface IMonitor { void Log(string message, LogLevel level); }

    internal static class Context
    {
        public static bool IsWorldReady = true;
        public static bool IsMainPlayer = true;
        public static bool IsPlayerFree = true;
    }

    internal class IReflectionHelper
    {
        public Func<T> GetFieldValue<T>(object instance, string name) =>
            () => (T)instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(instance);

        public Field<T> GetField<T>(object instance, string name) => new(GetFieldValue<T>(instance, name));
        internal record Field<T>(Func<T> GetValue);
    }

    internal class IModHelper
    {
        public CommandRegistry ConsoleCommands { get; } = new();
        public int Writes;
        public bool FailWrites;
        public void WriteConfig<T>(T config)
        {
            if (FailWrites) throw new System.IO.IOException("Read-only");
            Writes++;
        }
        public IReflectionHelper Reflection { get; } = new();
        public IModHelper Events => this;
        public IModHelper GameLoop => this;
        public event EventHandler<DayStartedEventArgs> DayStarted;
        public event EventHandler<UpdateTickedEventArgs> UpdateTicked;
        public void StartDay() => DayStarted?.Invoke(this, new());
        public void Tick() => UpdateTicked?.Invoke(this, new());
    }
}

namespace StardewValley
{
    internal class Net<T> { public T Value { get; set; } }
    internal class World
    {
        public bool IsPaused;
        public int[] MuseumPieces = Array.Empty<int>();
    }
    internal class ReadyChecks
    {
        public Dictionary<string, int> Counts = new();
        public HashSet<string> Finished = new();
        public int GetNumberReady(string name) => Counts.GetValueOrDefault(name);
        public bool IsReady(string name) => Finished.Contains(name);
    }
    internal class DaySync
    {
        public bool Active;
        public bool hasInstance() => Active;
    }

    internal static partial class Game1
    {
        public static Farmer player;
        public static readonly Dictionary<long, Farmer> otherFarmers = new();
        public static class Multiplayer
        {
            public static bool isDisconnecting(Farmer farmer) => farmer.Leaving;
            public static void sendChatMessage(LocalizedContentManager.LanguageCode language, string text, long id) =>
                Replies.Add((id, text));
        }

        public static readonly Net<World> netWorldState = new();
        public static ReadyChecks netReady;
        public static DaySync newDaySync;
        public static bool newDay, showingEndOfNightStuff, fadeToBlack, globalFade, isWarping;
        public static bool Fading;
        public static bool IsFading() => Fading || fadeToBlack || globalFade;
        public static bool eventUp, dialogueUp, freezeControls;
        public static object farmEvent, currentMinigame, locationRequest;
        public static readonly List<long> weddingsToday = new();
        public static readonly List<LetterViewerMenu> mailbox = new();
        public static Event CurrentEvent;
        public static IClickableMenu activeClickableMenu;
        public static GameLocation currentLocation;
        public static Farm Farm;
        public static string currentSeason, whereIsTodaysFest;
        public static int timeOfDay, weatherIcon, dayOfMonth, season;
        public static int year = 1;
        public static class Date { public static int DayOfMonth => dayOfMonth; public static int Season => season; }
        public static class stats { public static int DaysPlayed { get; set; } }

        public static readonly List<string> Warps = new();
        public static int SleepRequests;
        public static bool isFestival() => CurrentEvent?.isFestival == true;
        public static bool IsRainingHere(GameLocation location) => false;
        public static Farm getFarm() => Farm;
        public static GameLocation getLocationFromName(string name) => new FarmHouse();
        public static string getLocationRequest(string name) => name;
        public static void addMailForTomorrow(string mail, bool noLetter, bool sendToEveryone) =>
            player.mailForTomorrow.Add(mail + "%&NL&%");
        public static void warpFarmer(string name, int x, int y, int facing)
        {
            if (name == whereIsTodaysFest)
            {
                activeClickableMenu = new ReadyCheckDialog("festivalStart");
                return;
            }
            Warps.Add(name);
            locationRequest = name;
            isWarping = true;
        }

        public static void Reset()
        {
            StardewModdingAPI.Context.IsPlayerFree = true;
            Fading = false;
            player = new();
            Replies.Clear();
            game1 = new();
            otherFarmers.Clear();
            netWorldState.Value = new();
            netReady = new();
            newDaySync = new();
            newDay = showingEndOfNightStuff = fadeToBlack = globalFade = isWarping = false;
            eventUp = dialogueUp = freezeControls = false;
            farmEvent = currentMinigame = locationRequest = null;
            weddingsToday.Clear();
            mailbox.Clear();
            CurrentEvent = null;
            activeClickableMenu = null;
            currentLocation = Farm = new Farm { NameOrUniqueName = "Farm" };
            currentSeason = "spring";
            whereIsTodaysFest = null;
            timeOfDay = 600;
            dayOfMonth = 1;
            season = weatherIcon = stats.DaysPlayed = 0;
            Warps.Clear();
            SleepRequests = 0;
        }
    }

    internal class LocalizedContentManager
    {
        public enum LanguageCode { en }
        public static LanguageCode CurrentLanguageCode => LanguageCode.en;
        public string LoadString(string key) => key;
    }
    internal static partial class Utility
    {
        public static bool isFestivalDay(int day = 0, int season = 0) => Game1.weatherIcon == 1;
        public static void getDefaultWarpLocation(string name, ref int x, ref int y) => (x, y) = (2, 3);
    }

    internal class Item { public Item getOne() => new(); }
    internal partial class Farmer
    {
        public long UniqueMultiplayerID;
        public bool Leaving, PassingOut, passedOut;
        public readonly Net<bool> isInBed = new(), sleptInTemporaryBed = new(), newLostAndFoundItems = new();
        public readonly List<Item> luauIngredients = new(), returnedDonations = new();
        public readonly HashSet<string> eventsSeen = new(), mailForTomorrow = new(), mailReceived = new(), Quests = new();
        public readonly List<int> professions = new();
        public Farmer team => this;
        public Farmer FarmerSprite => this;
        public bool isPassingOut() => PassingOut;
        public int FacingDirection { get; set; } = 2;
        public int HouseUpgradeLevel { get; set; }
        public bool hasQuest(string id) => Quests.Contains(id);
        public void removeQuest(string id) => Quests.Remove(id);
        public bool hasCompletedCommunityCenter() => false;
        public void performRenovation(string house) { }
    }
    internal class FarmerCollection : List<Farmer> { public bool Any() => Count > 0; }
    internal class GameLocation
    {
        public string Name => NameOrUniqueName;
        public readonly FarmerCollection farmers = new();
        public string NameOrUniqueName = "FarmHouse", lastQuestionKey;
        public object afterQuestion;
        public void answerDialogueAction(string key, string[] args)
        {
            if (key != "Sleep_Yes") throw new InvalidOperationException(key);
            Game1.SleepRequests++;
            Game1.activeClickableMenu = new ReadyCheckDialog("sleep");
        }
    }
    internal partial class Farm : GameLocation
    {
        public readonly List<Building> buildings = new();
        public Building GetMainFarmHouse() => new(new FarmHouse());
        public (int X, int Y) GetMainFarmHouseEntry() => (10, 10);
        public void mailbox()
        {
            if (Game1.activeClickableMenu != null || Game1.mailbox.Count == 0)
                throw new InvalidOperationException("Mailbox used with a menu open or without mail");
            Game1.activeClickableMenu = Game1.mailbox[0];
            Game1.mailbox.RemoveAt(0);
        }
    }
    internal class Event
    {
        public static bool tryToLoadFestivalData(string festival, out string asset, out Dictionary<string, string> data,
            out string location, out int start, out int end)
        {
            asset = festival;
            data = null;
            location = "Town";
            start = 900;
            end = 1400;
            return festival == "spring13";
        }
        public string id = "";
        public bool isWedding, isFestival, skippable, skipped;
        public int Starts, Exits;
        public void skipEvent() => Game1.CurrentEvent = null;
        public bool isSpecificFestival(string key) => id == "festival_" + key;
        public void answerDialogueQuestion(object who, string key) => Starts++;
        public void forceEndFestival(Farmer who) { Exits++; Game1.CurrentEvent = null; }
        public void TryStartEndFestivalDialogue(Farmer who) => Game1.activeClickableMenu = new ReadyCheckDialog("festivalEnd");
    }
}

namespace StardewValley.Locations
{
    internal partial class Cabin : FarmHouse { public int upgradeLevel; }
    internal class FarmHouse : GameLocation
    {
        public (int X, int Y) getEntryLocation() => (5, 9);
        public FarmHouse Objects => this;
        public KeyValuePair<int, object>[] Pairs => Array.Empty<KeyValuePair<int, object>>();
    }
}

namespace StardewValley.Objects
{
    internal partial class Chest
    {
        public readonly Net<bool> giftbox = new();
        public void checkForAction(Farmer who) { }
    }
}

namespace StardewValley.Menus
{
    internal class IClickableMenu
    {
        public Action OnExit;
        public void exitThisMenu(bool playSound)
        {
            if (Game1.activeClickableMenu != this) throw new InvalidOperationException("Wrong menu closed");
            Game1.activeClickableMenu = null;
            OnExit?.Invoke();
        }
    }
    internal class ChatBox
    {
        public const int privateMessage = 3;
        public void globalInfoMessage(string text) => Messages.Add(text);
        public readonly List<string> Messages = new();
        public void textBoxEnter(string text) => Messages.Add(text);
        public virtual void receiveChatMessage(long id, int kind, LocalizedContentManager.LanguageCode language, string message) { }
    }
    internal class ReadyCheckDialog : IClickableMenu
    {
        public readonly string checkName;
        public bool Locked;
        public ReadyCheckDialog(string name)
        {
            checkName = name;
            Game1.netReady.Counts[name] = Game1.netReady.GetNumberReady(name) + 1;
        }
        public bool isCancelable() => !Locked;
        public void cancel()
        {
            Game1.netReady.Counts[checkName]--;
            exitThisMenu(false);
        }
    }
    internal class ShippingMenu : IClickableMenu
    {
        public ShippingMenu okButton => this;
        public ShippingMenu bounds => this;
        public (int X, int Y) Center => (1, 2);
        public bool Clicked;
        public void receiveLeftClick(int x, int y) => Clicked = true;
    }
    internal class SaveGameMenu : IClickableMenu { }
    internal class LetterViewerMenu : IClickableMenu { }
    internal class ItemGrabMenu : IClickableMenu
    {
        public const int source_overflow = 4;
        public int source;
        public ItemGrabMenu ItemsToGrabMenu => this;
        public readonly List<Item> actualInventory = new();
    }
    internal record Response(string responseKey);
    internal class DialogueBox : IClickableMenu
    {
        public Response[] responses;
        public bool isQuestion => responses != null;
        public int selectedResponse = -1;
        public void receiveLeftClick(int x, int y) => exitThisMenu(false);
    }
    internal class NamingMenu : IClickableMenu
    {
        public string Text = "Generated";
        public NamingMenu textBox => this;
        public void textBoxEnter(NamingMenu sender) => exitThisMenu(false);
    }
    internal class LevelUpMenu : IClickableMenu
    {
        private readonly List<int> professionsToChoose = new();
        public bool isActive = true, informationUp = true, isProfessionChooser, hasUpdatedProfessions;
        public int Removed, OrdinaryLevels;
        public readonly List<int> Perks = new();
        public void SetChoices(int a, int b) { professionsToChoose.AddRange(new[] { a, b }); hasUpdatedProfessions = true; }
        public void okButtonClicked() { isActive = false; OrdinaryLevels++; }
        public void getImmediateProfessionPerk(int id) => Perks.Add(id);
        public void RemoveLevelFromLevelList() => Removed++;
    }
}
