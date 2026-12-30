using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DedicatedServer.Config
{
    public sealed record PermissionGroup
    {
        public string Name { get; init; }
        public bool Pause { get; init; }
        public bool Build { get; init; }
        public bool Demolish { get; init; }
        public bool MoveBuildPermission { get; init; }

        internal static PermissionGroup[] Defaults() => new PermissionGroup[]
        {
            new() { Name = "Guest" },
            new() { Name = "Member", Pause = true, Build = true },
            new() { Name = "Moderator", Pause = true, Build = true, Demolish = true },
            new() { Name = "Admin", Pause = true, Build = true, Demolish = true, MoveBuildPermission = true }
        };

        internal static bool ValidName(string name) =>
            name != null && Regex.IsMatch(name, @"\A[A-Za-z0-9][A-Za-z0-9_-]{0,31}\z");

        internal bool Allows(string command) => command switch
        {
            "pause" => Pause,
            "build" => Build,
            "demolish" => Demolish,
            "mbp" => MoveBuildPermission,
            _ => false
        };

        internal PermissionGroup Set(string command, bool enabled) => command switch
        {
            "pause" => this with { Pause = enabled },
            "build" => this with { Build = enabled },
            "demolish" => this with { Demolish = enabled },
            "mbp" => this with { MoveBuildPermission = enabled },
            _ => throw new ArgumentException("Unknown private command.", nameof(command))
        };
    }

    public sealed record PlayerGroup
    {
        // Keep the full signed 64-bit ID intact through the panel's JSON parser.
        public string FarmerId { get; init; }
        public string Group { get; init; }
    }

    internal sealed class GroupPermissions
    {
        internal static readonly string[] Commands = { "pause", "build", "demolish", "mbp" };

        private readonly Dictionary<string, PermissionGroup> groups = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<long, PermissionGroup> assignments = new();
        private readonly PermissionGroup fallback;

        public static bool TryId(string value, out long id) =>
            long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out id)
            && id != 0 && value == id.ToString(CultureInfo.InvariantCulture);

        public GroupPermissions(ModConfig config)
        {
            foreach (var group in config.PermissionGroups ?? Array.Empty<PermissionGroup>())
            {
                if (!PermissionGroup.ValidName(group?.Name) || !groups.TryAdd(group.Name, group))
                    throw new ArgumentException("PermissionGroups needs unique names of 1–32 letters, digits, dashes or underscores, starting with a letter or digit.");
            }
            fallback = Find(config.DefaultGroup) ?? throw new ArgumentException("DefaultGroup must name a permission group.");
            if (config.PlayerGroups == null)
                throw new ArgumentException("PlayerGroups must be an array.");
            foreach (var player in config.PlayerGroups)
            {
                if (!TryId(player?.FarmerId, out long id) || Find(player.Group) is not { } group || !assignments.TryAdd(id, group))
                    throw new ArgumentException("PlayerGroups needs one row per signed farmhand ID with an existing group.");
            }
        }

        public PermissionGroup Find(string name) => name == null ? null : groups.GetValueOrDefault(name);
        public PermissionGroup For(long id) => assignments.GetValueOrDefault(id, fallback);
        public bool InUse(PermissionGroup group) => group == fallback || assignments.ContainsValue(group);
    }
}
