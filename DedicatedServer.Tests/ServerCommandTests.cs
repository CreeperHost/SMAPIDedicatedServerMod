using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using DedicatedServer.Config;
using DedicatedServer.MessageCommands;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Locations;
using StardewValley.Menus;
using Xunit;

namespace DedicatedServer.Tests;

public partial class HostAutomationTests
{
    private readonly ConsoleLog log = new();
    private Farmer Alpha => Game1.otherFarmers[1];
    private Farmer Bravo => Game1.otherFarmers[2];

    private ServerCommands StartCommands()
    {
        Alpha.Name = "Alpha One";
        Bravo.Name = "Bravo";
        Alpha.currentLocation = Bravo.currentLocation = Game1.Farm;
        Alpha.Tile = new(10, 10);
        Bravo.Tile = new(30, 10);
        var commands = new ServerCommands(helper, log, config);
        commands.Attach(chat);
        return commands;
    }

    private void Console(string command) => helper.ConsoleCommands.Send(command);
    private void Message(long id, string text, int kind = ChatBox.privateMessage) =>
        chat.receiveChatMessage(id, kind, LocalizedContentManager.LanguageCode.en, text);

    [Theory]
    [InlineData("06:00", 600)]
    [InlineData("19:50", 1950)]
    [InlineData("23:50", 2350)]
    [InlineData("00:00", 2400)]
    [InlineData("01:30", 2530)]
    [InlineData("01:50", 2550)]
    [InlineData("02:00", -1)]
    [InlineData("05:50", -1)]
    [InlineData("14:15", -1)]
    [InlineData("25:30", -1)]
    [InlineData("01:60", -1)]
    [InlineData(null, -1)]
    public void BedtimeUsesStardewClock(string input, int expected) =>
        Assert.Equal(expected, ModConfig.ParseBedtime(input));

    [Fact]
    public void ChangingBedtimeWithdrawsOnlyAnUnlockedSleepRequest()
    {
        StartCommands();
        Assert.Equal(2530, config.Bedtime);
        Console("/bedtime 23:40");
        // Finish the normal morning exit so cancelling sleep won't trigger a first exit.
        Game1.currentLocation = new FarmHouse();
        Tick(3);
        Assert.Equal("Farm", Assert.Single(Game1.Warps));
        Game1.isWarping = false;
        Game1.locationRequest = null;
        Game1.currentLocation = Game1.Farm;
        Game1.Warps.Clear();
        Game1.timeOfDay = 2330;
        Tick(90);
        Assert.Empty(Game1.Warps);
        Assert.Null(Game1.activeClickableMenu);
        Game1.timeOfDay = 2340;
        Tick();
        Assert.Equal("FarmHouse", Assert.Single(Game1.Warps));
        Game1.isWarping = false;
        Game1.locationRequest = null;
        Game1.currentLocation = new FarmHouse();
        Tick(65);
        var dialog = Assert.IsType<ReadyCheckDialog>(Game1.activeClickableMenu);
        dialog.Locked = true;
        Console("/bedtime 00:10");
        Tick();
        Assert.Same(dialog, Game1.activeClickableMenu);
        dialog.Locked = false;
        Tick();
        Assert.Null(Game1.activeClickableMenu);
        Assert.False(Game1.player.isInBed.Value);
        Game1.timeOfDay = 2400;
        Tick(65);
        Assert.Null(Game1.activeClickableMenu);
        Game1.timeOfDay = 2410;
        Tick(65);
        Assert.Equal(2, Game1.SleepRequests);
        Console("/bedtime 01:57");
        Assert.Equal(2410, config.Bedtime);
        Assert.Equal(2, helper.Writes);
    }

    [Fact]
    public void EarlyBedtimeDoesNotPreemptMailOrFestivalEntry()
    {
        config.HostBedtime = "06:00";
        Game1.currentLocation = new FarmHouse();
        helper.StartDay();
        Game1.mailbox.Add(new LetterViewerMenu());
        Tick(80);
        Assert.Empty(Game1.mailbox);
        Assert.IsType<ReadyCheckDialog>(Game1.activeClickableMenu);
        Game1.dayOfMonth = 13;
        Game1.weatherIcon = 1;
        Game1.whereIsTodaysFest = "Town";
        Game1.timeOfDay = 1000;
        Game1.netReady.Counts["festivalStart"] = 2;
        Tick(3);
        Assert.Equal("festivalStart", Assert.IsType<ReadyCheckDialog>(Game1.activeClickableMenu).checkName);
    }

    [Fact]
    public void FreshGuestHasNoPrivateCommandsAndNoConsoleAdministration()
    {
        StartCommands();
        Assert.Equal("Guest", config.DefaultGroup);
        Assert.Empty(config.PlayerGroups);
        foreach (string command in new[] { "pause", "build log_cabin", "demolish", "mbp on", "movepermissiong owned",
            "group assign Admin #1", "access Guest pause on", "/group default Admin" })
            Message(1, command);
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Assert.Empty(Game1.Farm.buildings);
        Assert.Equal("off", config.MoveBuildPermission);
        Assert.Empty(config.PlayerGroups);
        Assert.Equal(0, helper.Writes);
        Console("/group assign Admin #1");
        Message(1, "group default Admin");
        Message(1, "access Guest pause on");
        Message(2, "pause");
        Assert.Equal("Guest", config.DefaultGroup);
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Assert.Equal(1, helper.Writes);
    }

    [Theory]
    [InlineData("Guest", false, false, false, false)]
    [InlineData("Member", true, true, false, false)]
    [InlineData("Moderator", true, true, true, false)]
    [InlineData("Admin", true, true, true, true)]
    public void PresetRights(string name, bool pause, bool build, bool demolish, bool move)
    {
        var group = new GroupPermissions(config).Find(name);
        Assert.Equal(pause, group.Allows("pause"));
        Assert.Equal(build, group.Allows("build"));
        Assert.Equal(demolish, group.Allows("demolish"));
        Assert.Equal(move, group.Allows("mbp"));
        Assert.False(group.Allows("access"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("al")]
    [InlineData("allow:0")]
    [InlineData("allow:")]
    [InlineData("deny:2,")]
    [InlineData("deny:123,Alpha")]
    [InlineData("deny:9223372036854775808")]
    [InlineData("all:1")]
    public void MalformedPreviewRuleCannotBecomeAGrant(string text)
    {
        var warnings = new System.Collections.Generic.List<string>();
        Assert.True(PermissionMigration.Upgrade(config, new System.Collections.Generic.Dictionary<string, object>
            { ["PauseCommandAccess"] = text }, warnings.Add));
        Assert.Single(warnings);
        var group = new GroupPermissions(config).For(1);
        Assert.False(group.Pause);
        Assert.False(group.Build);
        Assert.False(group.Demolish);
        Assert.False(group.MoveBuildPermission);
    }

    [Theory]
    [InlineData("FarmName", "Fresh")]
    [InlineData("MoveBuildPermission", "off")]
    [InlineData("MoveBuildPermission", "owned")]
    [InlineData("movebuildpermission", "on")]
    public void PartialFreshConfigKeepsGuestAndDoesNotOptIntoLegacyAccess(string key, string value)
    {
        var initial = new Dictionary<string, object> { [key] = value };
        Assert.True(PermissionMigration.Upgrade(config, initial, Assert.Fail));
        Assert.Equal("Guest", new GroupPermissions(config).For(123).Name);
    }

    [Fact]
    public void PartialCommandRulesOnlyGrantTheSpecifiedRights()
    {
        var initial = new Dictionary<string, object> { ["PauseCommandAccess"] = "allow:123" };
        Assert.True(PermissionMigration.Upgrade(config, initial, Assert.Fail));
        var permissions = new GroupPermissions(config);
        Assert.Equal("Guest", permissions.For(456).Name);
        Assert.Equal(new PermissionGroup { Pause = true }, permissions.For(123) with { Name = null });
    }

    // The complete configuration written by 2.0.0, including fields with null values.
    private static Dictionary<string, object> Version200Config() => new()
    {
        ["FarmName"] = "Orchard", ["StartingCabins"] = 2, ["CabinLayout"] = "separate",
        ["ProfitMargin"] = "normal", ["MoneyStyle"] = "shared", ["FarmType"] = "standard",
        ["CommunityCenterBundles"] = "normal", ["GuaranteeYear1Completable"] = false,
        ["MineRewards"] = "normal", ["SpawnMonstersOnFarmAtNight"] = false, ["RandomSeed"] = null,
        ["AcceptPet"] = true, ["PetSpecies"] = "dog", ["PetBreed"] = 0, ["PetName"] = "Stella",
        ["MushroomsOrBats"] = "Mushrooms", ["EnableCropSaver"] = true,
        ["PurchaseJojaMembership"] = false, ["MoveBuildPermission"] = "off"
    };

    [Fact]
    public void MissingLegacyFieldsOrNewBedtimeKeepGuest()
    {
        foreach (string key in Version200Config().Keys)
        {
            var partial = Version200Config();
            partial.Remove(key);
            var fresh = new ModConfig();
            Assert.True(PermissionMigration.Upgrade(fresh, partial, Assert.Fail));
            Assert.Equal("Guest", fresh.DefaultGroup);
        }

        var current = Version200Config();
        current["HostBedtime"] = "23:40";
        Assert.True(PermissionMigration.Upgrade(config, current, Assert.Fail));
        Assert.Equal("Guest", config.DefaultGroup);
    }

    [Fact]
    public void UpgradePreservesOldServerAndIgnoresStaleRulesAfterConversion()
    {
        var existing = Version200Config();
        Assert.True(PermissionMigration.Upgrade(config, existing, Assert.Fail));
        Assert.Equal("Admin", config.DefaultGroup);
        Assert.Empty(config.PlayerGroups);
        existing["PermissionGroups"] = config.PermissionGroups;
        existing["BuildCommandAccess"] = "all";
        config.DefaultGroup = "Guest";
        Assert.False(PermissionMigration.Upgrade(config, existing, Assert.Fail));
        Assert.Equal("Guest", config.DefaultGroup);
    }

    [Theory]
    [InlineData("Password", null)]
    [InlineData("Password", "")]
    [InlineData("password", "example")]
    [InlineData("PasswordProtected", null)]
    [InlineData("PASSWORDPROTECTED", false)]
    public void EitherLegacyPasswordKeyKeepsUnassignedFarmhandsOnGuest(string key, object value)
    {
        var existing = Version200Config();
        existing[key] = value;
        Assert.True(PermissionMigration.Upgrade(config, existing, Assert.Fail));
        Assert.Equal("Guest", config.DefaultGroup);
        Assert.Empty(config.PlayerGroups);
        var guest = new GroupPermissions(config).For(123);
        Assert.DoesNotContain(GroupPermissions.Commands, guest.Allows);
    }

    [Fact]
    public void PasswordSettingsOverrideOlderRulesButNeverReplaceConfiguredGroups()
    {
        var existing = Version200Config();
        existing["Password"] = null;
        existing["PasswordProtected"] = new Dictionary<string, bool> { ["Pause"] = false, ["Demolish"] = true };
        existing["PauseCommandAccess"] = "all";
        existing["DemolishCommandAccess"] = "allow:123";
        Assert.True(PermissionMigration.Upgrade(config, existing, Assert.Fail));
        Assert.Equal("Guest", config.DefaultGroup);
        Assert.Empty(config.PlayerGroups);

        existing["DefaultGroup"] = config.DefaultGroup = "Member";
        existing["PlayerGroups"] = config.PlayerGroups = new[] { new PlayerGroup { FarmerId = "123", Group = "Moderator" } };
        Assert.False(PermissionMigration.Upgrade(config, existing, Assert.Fail));
        Assert.Equal("Member", config.DefaultGroup);
        Assert.Equal("Moderator", new GroupPermissions(config).For(123).Name);
    }

    [Fact]
    public void AllLegacyCombinationsPreserveEachFarmhandsEffectiveRights()
    {
        // One farmhand for every permission combination. Repeat for every default policy.
        for (int baseline = 0; baseline < 16; baseline++)
        {
            var original = new System.Collections.Generic.Dictionary<string, object>();
            string[] keys = { "PauseCommandAccess", "BuildCommandAccess", "DemolishCommandAccess", "MoveBuildPermissionCommandAccess" };
            for (int bit = 0; bit < 4; bit++)
            {
                var ids = Enumerable.Range(0, 16).Where(bits => ((baseline ^ bits) & (1 << bit)) != 0)
                    .Select(bits => long.MinValue + bits);
                original[keys[bit]] = ((baseline & (1 << bit)) == 0 ? "allow:" : "deny:") + string.Join(",", ids);
            }
            var converted = new ModConfig();
            Assert.True(PermissionMigration.Upgrade(converted, original, Assert.Fail));
            var permissions = new GroupPermissions(converted);
            Assert.Equal(16, converted.PermissionGroups.Length);
            Assert.Equal(15, converted.PlayerGroups.Length);
            for (int bits = 0; bits < 16; bits++)
            {
                var group = permissions.For(long.MinValue + bits);
                Assert.Equal((bits & 1) != 0, group.Pause);
                Assert.Equal((bits & 2) != 0, group.Build);
                Assert.Equal((bits & 4) != 0, group.Demolish);
                Assert.Equal((bits & 8) != 0, group.MoveBuildPermission);
                if (bits == baseline) Assert.Same(group, permissions.For(99));
            }
        }
    }

    [Fact]
    public void EditsAffectEveryMemberAndClearingAnAssignmentRestoresDefault()
    {
        StartCommands();
        Console("/group create Helpers");
        Console("/group assign helpers Alpha One");
        Console("/group assign Helpers #2");
        Console("/group remove Helpers");
        Assert.NotNull(new GroupPermissions(config).Find("Helpers"));
        Message(1, "pause");
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Console("/access HELPERS pause on");
        Message(1, "pause");
        Assert.True(Game1.netWorldState.Value.IsPaused);
        Message(2, "pause");
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Console("/group assign Moderator #1");
        Console("/group clear #2");
        Assert.Single(config.PlayerGroups);
        Console("/group default Helpers");
        Message(2, "pause");
        Assert.True(Game1.netWorldState.Value.IsPaused);
        Console("/group remove Helpers");
        Assert.NotNull(new GroupPermissions(config).Find("Helpers"));
        Console("/group default Guest");
        Console("/group remove Helpers");
        Assert.Null(new GroupPermissions(config).Find("Helpers"));
        Assert.Equal("Moderator", new GroupPermissions(config).For(1).Name);
    }

    [Theory]
    [InlineData("duplicateId")]
    [InlineData("invalidId")]
    [InlineData("duplicateName")]
    [InlineData("unknownGroup")]
    [InlineData("missingDefault")]
    [InlineData("nullGroup")]
    [InlineData("missingRows")]
    public void InvalidPoliciesDisablePrivateAccessEvenWithOpenDefault(string error)
    {
        config.DefaultGroup = "Admin";
        var row = new PlayerGroup { FarmerId = "1", Group = "Guest" };
        switch (error)
        {
            case "duplicateId": config.PlayerGroups = new[] { row, row with { Group = "Admin" } }; break;
            case "invalidId": config.PlayerGroups = new[] { row with { FarmerId = "9223372036854775808" } }; break;
            case "duplicateName": config.PermissionGroups[0] = new PermissionGroup { Name = "ADMIN" }; break;
            case "unknownGroup": config.PlayerGroups = new[] { row with { Group = "Removed" } }; break;
            case "missingDefault": config.DefaultGroup = "Missing"; break;
            case "nullGroup": config.PermissionGroups[1] = null; break;
            case "missingRows": config.PlayerGroups = null; break;
        }
        StartCommands();
        Message(1, "pause");
        Message(2, "mbp on");
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Assert.Equal("off", config.MoveBuildPermission);
        Assert.Contains(log.Messages, text => text.Contains("Private commands disabled"));
        Console("/pause on");
        Assert.True(Game1.netWorldState.Value.IsPaused);
    }

    [Fact]
    public void OnlyConnectedFarmhandsCanUseTheirOwnPermissions()
    {
        var commands = StartCommands();
        Console("/group assign Member Alpha One");
        Console("/group create Movers");
        Console("/access Movers mbp on");
        Console("/group assign Movers Bravo");
        Alpha.Name = "Renamed";
        Bravo.Name = "Alpha One";
        Message(1, "pause", 0);
        Message(72, "pause");
        Message(2, "pause");
        Message(2, "access pause all");
        Message(2, "/access pause all");
        Message(2, "bedtime 21:00");
        Message(1, "movepermissiong on");
        Message(1, "MoveBuildPermission on");
        Message(1, "mbp on");
        Assert.Equal("Member", new GroupPermissions(config).For(1).Name);
        Assert.Equal("01:30", config.HostBedtime);
        Assert.Equal("off", config.MoveBuildPermission);
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Message(1, "pause");
        Assert.True(Game1.netWorldState.Value.IsPaused);
        Message(2, "MBP owned");
        Assert.Equal("owned", config.MoveBuildPermission);
        Assert.Contains("/mbp owned", chat.Messages);
        Assert.Equal(2, Game1.Replies.Last().Id);
        Alpha.Leaving = true;
        Message(1, "pause");
        Assert.True(Game1.netWorldState.Value.IsPaused);
        Console("/pause off");
        commands.Detach();
        Message(2, "mbp off");
        Console("/mbp off");
        Assert.Equal("owned", config.MoveBuildPermission);
        Alpha.Leaving = false;
        commands.Attach(chat);
        commands.Attach(chat);
        Message(1, "pause");
        Assert.True(Game1.netWorldState.Value.IsPaused);
    }

    [Fact]
    public void AmbiguousNamesRequireIdAndConsoleCanRevokeOffline()
    {
        StartCommands();
        Alpha.Name = "BRAVO";
        Console("/group assign Admin Bravo");
        Console("/build stone_cabin Bravo");
        Assert.Empty(config.PlayerGroups);
        Assert.Empty(Game1.Farm.buildings);
        Console("/group assign Admin #1");
        Console("/group assign Member #-9223372036854775808");
        Assert.Equal(2, config.PlayerGroups.Length);
        Game1.otherFarmers.Remove(1);
        Console("/group clear #1");
        Assert.Equal("-9223372036854775808", Assert.Single(config.PlayerGroups).FarmerId);
        Console("/group clear #-9223372036854775808");
        Assert.Empty(config.PlayerGroups);
    }

    [Fact]
    public void FailedWriteDoesNotGrantAccessOrApplySettings()
    {
        StartCommands();
        helper.FailWrites = true;
        Console("/group default Admin");
        Console("/group assign Admin Alpha One");
        Console("/access Guest pause on");
        Message(1, "pause");
        Console("/movebuildpermission on");
        Console("/bedtime 00:10");
        Assert.Equal("Guest", config.DefaultGroup);
        Assert.Empty(config.PlayerGroups);
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Assert.Equal("off", config.MoveBuildPermission);
        Assert.Equal(2530, config.Bedtime);
        Assert.Empty(chat.Messages);
        Assert.Equal(0, helper.Writes);
    }

    [Fact]
    public void ExistingConsoleCommandDoesNotPreventOtherRegistrations()
    {
        int handled = 0;
        helper.ConsoleCommands.Add("/players", "Another mod", (_, _) => handled++);
        StartCommands();
        Console("/players");
        Console("/bedtime 22:20");
        Assert.Equal(1, handled);
        Assert.Equal(2220, config.Bedtime);
        Assert.Contains(log.Messages, line => line.Contains("register /players"));
    }

    [Fact]
    public void IgnoreUnrelatedRepliesAndUnnamedFarmhands()
    {
        StartCommands();
        Message(1, "yes");
        Message(2, "no");
        Alpha.Name = "";
        Console("/build");
        Message(1, "pause");
        Assert.Empty(Game1.Replies);
        Assert.Empty(Game1.Farm.buildings);
        Assert.False(Game1.netWorldState.Value.IsPaused);
    }

    [Fact]
    public void PauseCannotInterruptLockedSleepOrLateSaveMenu()
    {
        config.DefaultGroup = "Admin";
        StartCommands();
        Game1.netReady.Finished.Add("sleep");
        Message(1, "pause");
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Game1.netReady.Finished.Clear();
        Game1.activeClickableMenu = new SaveGameMenu();
        Console("/pause on");
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Game1.activeClickableMenu = null;
        Console("/pause on");
        Assert.True(Game1.netWorldState.Value.IsPaused);
    }

    [Fact]
    public void NeitherConsoleNorChatInterruptOvernightMenus()
    {
        config.DefaultGroup = "Admin";
        StartCommands();
        var shipping = new ShippingMenu();
        Game1.activeClickableMenu = shipping;
        Game1.newDaySync.Active = true;
        Console("/pause on");
        Message(2, "pause");
        Console("/build log_cabin Alpha One");
        Message(1, "build plank_cabin");
        Console("/demolish Bravo");
        Tick();
        Assert.Empty(Game1.Farm.buildings);
        Assert.False(Game1.netWorldState.Value.IsPaused);
        Assert.Same(shipping, Game1.activeClickableMenu);
        Assert.True(shipping.Clicked);
    }

    [Fact]
    public void DelayedBuildRechecksPermissionLocationAndSession()
    {
        config.DefaultGroup = "Admin";
        var commands = StartCommands();
        var mutex = Game1.player.buildLock;
        mutex.Delayed = true;
        Message(1, "build stone_cabin");
        Console("/access Admin build off");
        mutex.Pending();
        Assert.True(mutex.Released);
        Assert.Empty(Game1.Farm.buildings);
        Console("/build log_cabin Alpha One");
        Alpha.Tile = new(21, 23);
        mutex.Pending();
        Assert.Empty(Game1.Farm.buildings);
        Console("/build log_cabin Alpha One");
        commands.Detach();
        mutex.Pending();
        Assert.Empty(Game1.Farm.buildings);
        commands.Attach(chat);
        Console("/build plank_cabin #1");
        mutex.Pending();
        var cabin = Assert.Single(Game1.Farm.buildings);
        Assert.Equal("Plank Cabin", cabin.skinId.Value);
        Assert.Equal(19, cabin.tileX.Value);
        Assert.Equal(24, cabin.tileY.Value);
        Assert.Null(Game1.game1.instanceGameLocation);
    }

    [Fact]
    public void ConfirmationsCannotCrossChannelsPlayersOrBuildings()
    {
        config.DefaultGroup = "Admin";
        StartCommands();
        Message(1, "build log_cabin");
        Message(2, "build stone_cabin");
        var farm = Game1.Farm;
        Assert.Equal(2, farm.buildings.Count);
        Console("/demolish Alpha One");
        Message(1, "yes");
        Console("/yes Bravo");
        Assert.Equal(2, farm.buildings.Count);
        Alpha.Tile = Bravo.Tile;
        Console("/yes Alpha One");
        Assert.Equal(2, farm.buildings.Count);
        Console("/demolish Alpha One");
        Console("/no #1");
        Console("/yes #1");
        Assert.Equal(2, farm.buildings.Count);
        Console("/demolish Bravo");
        Console("/yes Bravo");
        Assert.Single(farm.buildings);
    }

    [Theory]
    [InlineData("disconnect")]
    [InlineData("day")]
    [InlineData("revoke")]
    [InlineData("title")]
    public void PendingDemolitionClearsWhenContextChanges(string reason)
    {
        config.DefaultGroup = "Admin";
        var commands = StartCommands();
        Message(1, "build stone_cabin");
        var cabin = (Cabin)Assert.Single(Game1.Farm.buildings).GetIndoors();
        cabin.owner = new Farmer();
        cabin.owner.isCustomized.Value = true;
        Message(1, "demolish");
        Assert.Single(Game1.Farm.buildings);
        switch (reason)
        {
            case "disconnect": commands.Forget(1); break;
            case "day": commands.NewDay(); break;
            case "title": commands.Detach(); commands.Attach(chat); break;
            case "revoke": Console("/access Admin demolish off"); Console("/access Admin demolish on"); break;
        }
        Message(1, "yes");
        Assert.Single(Game1.Farm.buildings);
        Message(1, "demolish");
        Message(1, "yes");
        Assert.Empty(Game1.Farm.buildings);
    }

    [Fact]
    public void FarmhandCannotRemoveOccupiedCabinOrLastShippingBin()
    {
        config.DefaultGroup = "Admin";
        StartCommands();
        Message(1, "build stone_cabin");
        var building = Assert.Single(Game1.Farm.buildings);
        var cabin = (Cabin)building.GetIndoors();
        cabin.IsOwnerActivated = true;
        Message(1, "demolish");
        Assert.Single(Game1.Farm.buildings);
        cabin.IsOwnerActivated = false;
        building.buildingType.Value = "Shipping Bin";
        Console("/demolish Alpha One");
        Console("/yes Alpha One");
        Assert.Single(Game1.Farm.buildings);
    }

    [Fact]
    public void AllPlayersIncludesOfflineFarmhandsWithoutListingHostOrEmptyCabins()
    {
        StartCommands();
        Alpha.isCustomized.Value = true;
        Alpha.Leaving = true;
        Game1.player.Name = "CreeperHost";
        Game1.player.isCustomized.Value = true;
        Console("/group assign Moderator #1");
        Console("/players");
        Assert.Equal("Bravo (#2) [Guest]", log.Messages.Last());
        Console("/players all");
        Assert.Equal("Alpha One (#1) [Moderator]", log.Messages.Last());
        Bravo.isCustomized.Value = true;
        Console("/players all");
        Assert.Equal("Alpha One (#1) [Moderator], Bravo (#2) [Guest]", log.Messages.Last());
    }

    [Fact]
    public void PlayerListContainsOnlyNamesAndRecoversFromWriteFailure()
    {
        string path = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid() + ".playerlist.json");
        var errors = new System.Collections.Generic.List<string>();
        var file = new PlayerListFile(path, errors.Add);
        try
        {
            Assert.True(file.Write(new[] { "Zoë", "A \"name\"" }));
            using var data = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal("players", Assert.Single(data.RootElement.EnumerateObject()).Name);
            Assert.Equal(new[] { "A \"name\"", "Zoë" }, data.RootElement.GetProperty("players").EnumerateArray().Select(p => p.GetString()));
            Directory.CreateDirectory(path + ".tmp");
            Assert.False(file.Write(Array.Empty<string>()));
            Assert.False(file.Write(Array.Empty<string>()));
            Assert.Single(errors);
            Assert.Contains("players", File.ReadAllText(path));
            Directory.Delete(path + ".tmp");
            Assert.True(file.Write(Array.Empty<string>()));
            Assert.Equal("{\"players\":[]}", File.ReadAllText(path));
            File.Delete(path);
            Assert.True(file.Write(Array.Empty<string>()));
            Assert.True(File.Exists(path));
        }
        finally
        {
            if (Directory.Exists(path + ".tmp")) Directory.Delete(path + ".tmp");
            if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
            File.Delete(path);
        }
    }
}
