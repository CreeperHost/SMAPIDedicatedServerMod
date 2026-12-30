using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DedicatedServer.Config
{
    /// <summary>One-time upgrade from legacy passwords, 2.0.0 or per-command access rules.</summary>
    internal static class PermissionMigration
    {
        // 2.0.0 wrote these keys together. MoveBuildPermission alone is a game setting.
        private static readonly string[] Version200Fields =
        {
            "FarmName", "StartingCabins", "CabinLayout", "ProfitMargin", "MoneyStyle", "FarmType",
            "CommunityCenterBundles", "GuaranteeYear1Completable", "MineRewards", "SpawnMonstersOnFarmAtNight",
            "RandomSeed", "AcceptPet", "PetSpecies", "PetBreed", "PetName", "MushroomsOrBats",
            "EnableCropSaver", "PurchaseJojaMembership", "MoveBuildPermission"
        };

        private static readonly (string Key, string Command)[] LegacyRules =
        {
            ("PauseCommandAccess", "pause"),
            ("BuildCommandAccess", "build"),
            ("DemolishCommandAccess", "demolish"),
            ("MoveBuildPermissionCommandAccess", "mbp")
        };

        public static bool Upgrade(ModConfig config, IDictionary<string, object> previous, Action<string> warn)
        {
            var values = new Dictionary<string, object>(previous, StringComparer.OrdinalIgnoreCase);
            if (values.ContainsKey(nameof(ModConfig.PermissionGroups)) || values.ContainsKey(nameof(ModConfig.DefaultGroup))
                || values.ContainsKey(nameof(ModConfig.PlayerGroups)))
                return false;

            // 1.1.3 also wrote every 2.0.0 field. A shared password can't identify individual farmhands.
            if (values.ContainsKey("Password") || values.ContainsKey("PasswordProtected"))
            {
                config.DefaultGroup = "Guest";
                return true;
            }

            if (!LegacyRules.Any(r => values.ContainsKey(r.Key)))
            {
                if (!values.ContainsKey(nameof(ModConfig.HostBedtime)) && Version200Fields.All(values.ContainsKey))
                    config.DefaultGroup = "Admin";
                return true;
            }

            var rules = new List<(string Command, bool DefaultAllowed, long[] Ids)>();
            var baseline = new PermissionGroup();
            foreach (var (key, command) in LegacyRules)
            {
                string text = values.TryGetValue(key, out var raw) ? raw as string : "none";
                var rule = Parse(text);
                if (rule == null)
                    warn($"Invalid {key}. Disabling private {command} during migration.");
                baseline = baseline.Set(command, rule?.DefaultAllowed == true);
                rules.Add((command, rule?.DefaultAllowed == true, rule?.Ids ?? Array.Empty<long>()));
            }

            var groups = PermissionGroup.Defaults().ToList();
            int migratedCount = 0;
            string Match(PermissionGroup rights)
            {
                var group = groups.FirstOrDefault(g => (g with { Name = null }) == rights);
                if (group != null)
                    return group.Name;
                group = rights with { Name = $"Migrated{++migratedCount}" };
                groups.Add(group);
                return group.Name;
            }

            config.DefaultGroup = Match(baseline);
            config.PlayerGroups = rules.SelectMany(r => r.Ids).Distinct().OrderBy(id => id).Select(id =>
            {
                var rights = baseline;
                foreach (var rule in rules)
                    if (rule.Ids.Contains(id))
                        rights = rights.Set(rule.Command, !rule.DefaultAllowed);
                return new PlayerGroup { FarmerId = id.ToString(CultureInfo.InvariantCulture), Group = Match(rights) };
            }).ToArray();
            config.PermissionGroups = groups.ToArray();
            return true;
        }

        private static (bool DefaultAllowed, long[] Ids)? Parse(string value)
        {
            var parts = value?.Trim().ToLowerInvariant().Split(':', StringSplitOptions.TrimEntries);
            if (parts?.Length == 1 && parts[0] is "all" or "none")
                return (parts[0] == "all", Array.Empty<long>());
            if (parts?.Length != 2 || parts[0] is not ("allow" or "deny"))
                return null;
            var ids = new HashSet<long>();
            foreach (string item in parts[1].Split(',', StringSplitOptions.TrimEntries))
            {
                if (!long.TryParse(item, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long id) || id == 0)
                    return null;
                ids.Add(id);
            }
            return (parts[0] == "deny", ids.ToArray());
        }
    }
}
