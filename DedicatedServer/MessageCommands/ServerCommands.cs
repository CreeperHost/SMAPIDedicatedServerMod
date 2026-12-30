using DedicatedServer.Chat;
using DedicatedServer.Config;
using DedicatedServer.HostAutomatorStages;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DedicatedServer.MessageCommands
{
    /// <summary>SMAPI owns stdin. Private messages have a smaller command set and a farmhand identity.</summary>
    internal sealed class ServerCommands
    {
        private readonly IModHelper helper;
        private readonly IMonitor monitor;
        private readonly ModConfig config;
        private readonly DemolishCommand demolish = new();
        private GroupPermissions permissions;
        private EventDrivenChatBox chat;

        public ServerCommands(IModHelper helper, IMonitor monitor, ModConfig config)
        {
            this.helper = helper;
            this.monitor = monitor;
            this.config = config;
            try
            {
                permissions = new GroupPermissions(config);
            }
            catch (ArgumentException ex)
            {
                monitor.Log($"Private commands disabled. {ex.Message}", LogLevel.Error);
            }

            Register("/players", "List farmhand IDs and groups. Use /players all to include offline farmhands.");
            Register("/group", "List groups, create, remove, set default, assign or clear a farmhand group.");
            Register("/bedtime", "Show or set host bedtime. /bedtime [HH:mm]");
            Register("/access", "Show or edit a group. /access <group> [pause|build|demolish|mbp on|off]");
            Register("/pause", "Toggle pause or explicitly set it. /pause [on|off]");
            Register("/mbp", "Set moving permission. /mbp <off|owned|on>");
            Register("/movebuildpermission", "Alias for /mbp <off|owned|on>.");
            Register("/build", "Build in front of an online farmer. /build <stone_cabin|plank_cabin|log_cabin> <player>");
            Register("/demolish", "Select the building in front of an online farmer. /demolish <player>");
            Register("/yes", "Confirm a console demolition. /yes <player>");
            Register("/no", "Cancel a console demolition. /no <player>");
        }

        private void Register(string command, string help)
        {
            try
            {
                helper.ConsoleCommands.Add(command, help, OnConsole);
            }
            catch (ArgumentException ex)
            {
                // A command registered by another mod must not prevent the farm starting.
                monitor.Log($"Couldn't register {command}. {ex.Message}", LogLevel.Warn);
            }
        }

        public void Attach(EventDrivenChatBox chatBox)
        {
            Detach();
            chat = chatBox;
            chat.ChatReceived += OnMessage;
        }

        public void Detach()
        {
            if (chat != null)
                chat.ChatReceived -= OnMessage;
            chat = null;
            demolish.Clear();
        }

        public void Forget(long id) => demolish.Forget(id);
        public void NewDay() => demolish.Clear();

        private static string Normalize(string command) => command.ToLowerInvariant() switch
        {
            "movebuildpermission" or "movepermissiong" => "mbp",
            string lower => lower
        };

        private static string RuleFor(string command) => command is "yes" or "no" ? "demolish" : command;
        private bool Allowed(string key, long id) =>
            permissions?.For(id).Allows(key) == true;
        private bool Hosting => chat != null && Context.IsWorldReady && Context.IsMainPlayer;
        private static IEnumerable<Farmer> Online() => Game1.otherFarmers.Values.Where(farmer =>
            farmer != null && farmer != Game1.player && !string.IsNullOrWhiteSpace(farmer.Name)
            && !Game1.Multiplayer.isDisconnecting(farmer));

        private void OnMessage(object sender, ChatEventArgs message)
        {
            if (!Hosting || message.ChatKind != ChatBox.privateMessage || string.IsNullOrWhiteSpace(message.Message))
                return;

            string[] tokens = message.Message.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string command = Normalize(tokens[0]);
            if (!GroupPermissions.Commands.Contains(RuleFor(command)))
                return; // Console administration is never reachable through private messages.
            var farmer = Online().FirstOrDefault(f => f.UniqueMultiplayerID == message.SourceFarmerId);
            if (farmer == null || (command is "yes" or "no" && !demolish.AwaitingReply(farmer.UniqueMultiplayerID)))
                return;
            void Reply(string text) => Game1.Multiplayer.sendChatMessage(LocalizedContentManager.CurrentLanguageCode, text, farmer.UniqueMultiplayerID);
            if (!Allowed(RuleFor(command), farmer.UniqueMultiplayerID))
            {
                Reply("You don't have permission to use this command.");
                return;
            }
            Run(command, tokens[1..], farmer, false, Reply);
        }

        private void Log(string message) => monitor.Log(message, LogLevel.Info);

        private static Farmer FindPlayer(string target)
        {
            if (target.StartsWith('#') && GroupPermissions.TryId(target[1..], out long id))
                return Online().FirstOrDefault(f => f.UniqueMultiplayerID == id);
            var matches = Online().Where(f => string.Equals(f.Name, target, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }

        private void OnConsole(string name, string[] args)
        {
            if (!Hosting)
            {
                Log("Wait until a farm is being hosted.");
                return;
            }
            string command = Normalize(name.TrimStart('/'));
            switch (command)
            {
                case "players":
                    if (args.Length > 1 || (args.Length == 1 && !args[0].Equals("all", StringComparison.OrdinalIgnoreCase)))
                    {
                        Log("Use /players or /players all.");
                        return;
                    }
                    var farmers = args.Length == 0 ? Online() : Game1.getAllFarmers().Where(f =>
                        f != null && f != Game1.player && f.isCustomized.Value && !string.IsNullOrWhiteSpace(f.Name));
                    var players = farmers.OrderBy(f => f.Name, StringComparer.Ordinal)
                        .Select(f => $"{f.Name} (#{f.UniqueMultiplayerID}) [{permissions?.For(f.UniqueMultiplayerID).Name ?? "disabled"}]").ToArray();
                    Log(players.Length != 0 ? string.Join(", ", players) : args.Length == 0 ? "No farmhands online." : "No saved farmhands.");
                    return;
                case "group":
                    Group(args);
                    return;
                case "access":
                    Access(args);
                    return;
                case "bedtime":
                    if (args.Length == 0)
                        Log("Host bedtime " + config.HostBedtime);
                    else if (args.Length != 1 || ModConfig.ParseBedtime(args[0]) < 0)
                        Log("Use /bedtime HH:mm in ten-minute steps from 06:00 through 01:50.");
                    else if (Save(value => config.HostBedtime = value, config.HostBedtime, args[0], Log))
                        Log("Host bedtime set to " + config.HostBedtime);
                    return;
            }
            Farmer farmer = null;
            if (command is "build" or "demolish" or "yes" or "no")
            {
                int first = command == "build" ? 1 : 0;
                farmer = FindPlayer(string.Join(" ", args.Skip(first)));
                if (farmer == null)
                {
                    Log("Specify one online farmhand by name or #ID. Use /players to list them.");
                    return;
                }
                args = args[..first];
            }
            Run(command, args, farmer, true, Log);
        }

        private void Group(string[] args)
        {
            if (permissions == null)
            {
                Log("Repair the permission settings in config.json and restart before managing groups.");
                return;
            }
            if (args.Length == 0)
            {
                Log($"Default group is {config.DefaultGroup}.");
                foreach (var item in config.PermissionGroups)
                    Describe(item);
                return;
            }

            string action = args[0].ToLowerInvariant();
            var group = args.Length > 1 ? permissions.Find(args[1]) : null;
            if (action == "create" && args.Length == 2)
            {
                if (group != null || !PermissionGroup.ValidName(args[1]))
                {
                    Log("Use a unique group name of 1–32 letters, digits, dashes or underscores, starting with a letter or digit.");
                    return;
                }
                var added = new PermissionGroup { Name = args[1] };
                if (SaveGroups(config.PermissionGroups.Append(added).ToArray()))
                    Describe(added);
                return;
            }
            if (action is "remove" or "default" or "assign" && group == null)
            {
                Log("Unknown group. Use /group to list groups.");
                return;
            }
            if (action == "remove" && args.Length == 2)
            {
                if (permissions.InUse(group))
                    Log("Change the default and reassign any members before removing this group.");
                else if (SaveGroups(config.PermissionGroups.Where(g => g != group).ToArray()))
                    Log($"Removed group {group.Name}.");
                return;
            }
            if (action == "default" && args.Length == 2)
            {
                if (SavePermissions(value => config.DefaultGroup = value, config.DefaultGroup, group.Name))
                    Log($"Unassigned farmhands now use {group.Name}.");
                return;
            }
            if ((action == "assign" && args.Length >= 3) || (action == "clear" && args.Length >= 2))
            {
                string target = string.Join(" ", args.Skip(action == "assign" ? 2 : 1));
                if (!TryTargetId(target, out long id))
                    return;
                var rows = config.PlayerGroups.Where(row => row.FarmerId != id.ToString(CultureInfo.InvariantCulture)).ToList();
                if (action == "assign")
                    rows.Add(new PlayerGroup { FarmerId = id.ToString(CultureInfo.InvariantCulture), Group = group.Name });
                if (SavePermissions(value => config.PlayerGroups = value, config.PlayerGroups, rows.ToArray()))
                    Log($"Farmhand #{id} now uses {permissions.For(id).Name}.");
                return;
            }
            Log("Use /group, /group create|remove|default <group>, /group assign <group> <player> or /group clear <player>.");
        }

        private bool TryTargetId(string target, out long id)
        {
            if (target.StartsWith('#') && GroupPermissions.TryId(target[1..], out id))
                return true; // Explicit IDs also work for offline farmhands.
            var farmer = FindPlayer(target);
            id = farmer?.UniqueMultiplayerID ?? 0;
            if (id != 0)
                return true;
            Log("Specify one online farmhand by name or a farmhand #ID. Use /players to list them.");
            return false;
        }

        private void Describe(PermissionGroup group)
        {
            string allowed = string.Join(", ", GroupPermissions.Commands.Where(group.Allows));
            Log($"{group.Name} allows {(allowed.Length == 0 ? "no private commands" : allowed)}.");
        }

        private void Access(string[] args)
        {
            var group = args.Length > 0 ? permissions?.Find(args[0]) : null;
            if (group == null)
            {
                Log("Use /access <group> [pause|build|demolish|mbp on|off]. Use /group to list groups.");
                return;
            }
            if (args.Length == 1)
            {
                Describe(group);
                return;
            }
            if (args.Length != 3 || !GroupPermissions.Commands.Contains(Normalize(args[1]))
                || args[2].ToLowerInvariant() is not ("on" or "off"))
            {
                Log($"Use /access {group.Name} <pause|build|demolish|mbp> <on|off>.");
                return;
            }
            var updated = group.Set(Normalize(args[1]), args[2].Equals("on", StringComparison.OrdinalIgnoreCase));
            if (SaveGroups(config.PermissionGroups.Select(g => g == group ? updated : g).ToArray()))
                Describe(updated);
        }

        private bool SaveGroups(PermissionGroup[] groups) =>
            SavePermissions(value => config.PermissionGroups = value, config.PermissionGroups, groups);

        private bool SavePermissions<T>(Action<T> set, T old, T value)
        {
            if (!Save(set, old, value, Log))
                return false;
            permissions = new GroupPermissions(config);
            demolish.Clear();
            return true;
        }

        private bool Save<T>(Action<T> set, T old, T value, Action<string> reply)
        {
            if (EqualityComparer<T>.Default.Equals(old, value))
                return true;
            set(value);
            try
            {
                helper.WriteConfig(config);
                return true;
            }
            catch (Exception ex)
            {
                set(old);
                monitor.Log($"Could not save server settings. {ex.Message}", LogLevel.Error);
                reply("Settings could not be saved. The previous value is still in use.");
                return false;
            }
        }

        private static bool Busy => BehaviorState.MustFinishTransition || Game1.netReady.IsReady("sleep")
            || Game1.activeClickableMenu is ShippingMenu or SaveGameMenu;

        private void Run(string command, string[] args, Farmer farmer, bool console, Action<string> reply)
        {
            string option = args.Length == 1 ? args[0].ToLowerInvariant() : null;
            if (command == "mbp")
            {
                if (option is not ("on" or "owned" or "off"))
                    reply("Use mbp off, owned or on.");
                else if (Save(value => config.MoveBuildPermission = value, config.MoveBuildPermission, option, reply))
                {
                    chat.textBoxEnter("/mbp " + option);
                    reply("MoveBuildPermission set to " + option + ".");
                }
                return;
            }
            if (Busy)
            {
                reply("Wait until the night, festival or wedding has finished.");
                return;
            }
            if (command == "pause")
            {
                if (args.Length > 0 && option is not ("on" or "off"))
                {
                    reply("Use pause, pause on or pause off.");
                    return;
                }
                if (!Online().Any())
                {
                    reply("Empty farms automatically pause until a player joins.");
                    return;
                }
                var world = Game1.netWorldState.Value;
                bool pause = option == null ? !world.IsPaused : option == "on";
                if (world.IsPaused != pause)
                {
                    world.IsPaused = pause;
                    chat.globalInfoMessage(pause ? "Paused" : "Resumed");
                }
                if (console)
                    reply(pause ? "Paused." : "Resumed.");
                return;
            }

            if (args.Length != (command == "build" ? 1 : 0))
            {
                reply(command == "build" ? "Use build stone_cabin, plank_cabin or log_cabin." : "Use " + command + " without arguments.");
                return;
            }
            if (BehaviorState.ChangingLocation)
            {
                reply("Wait for the host to finish changing location.");
                return;
            }
            // A network lock can arrive after a disconnect, revocation or save change.
            var session = chat;
            bool StillAllowed() => chat == session && Hosting && !Busy && !BehaviorState.ChangingLocation
                && Online().Contains(farmer) && (console || Allowed(RuleFor(command), farmer.UniqueMultiplayerID));
            if (command == "build")
                BuildCommand.Run(farmer, option, reply, StillAllowed);
            else
                demolish.Run(farmer, console, command, reply, StillAllowed);
        }
    }
}
