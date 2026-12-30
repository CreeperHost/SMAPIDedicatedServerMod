using StardewValley;
using StardewValley.Buildings;
using System;

namespace DedicatedServer.MessageCommands
{
    internal static class BuildCommand
    {
        public static void Run(Farmer farmer, string type, Action<string> reply, Func<bool> stillAllowed)
        {
            string skin = type.ToLowerInvariant() switch
            {
                "stone_cabin" => "Stone Cabin",
                "plank_cabin" => "Plank Cabin",
                "log_cabin" => "Log Cabin",
                _ => null
            };
            if (skin == null)
            {
                reply("Choose stone_cabin, plank_cabin or log_cabin.");
                return;
            }
            if (farmer.currentLocation is not Farm farm)
            {
                reply("The farmer must be on the farm.");
                return;
            }
            if (!Building.TryGetData("Cabin", out var data))
            {
                reply("Cabin building data is unavailable.");
                return;
            }

            var tile = farmer.Tile;
            int direction = farmer.FacingDirection;
            var point = tile;
            switch (direction)
            {
                case 1: point.X++; point.Y -= data.Size.Y / 2; break;
                case 2: point.X -= data.Size.X / 2; point.Y++; break;
                case 3: point.X -= data.Size.X; point.Y -= data.Size.Y / 2; break;
                default: point.X -= data.Size.X / 2; point.Y -= data.Size.Y; break;
            }

            var buildLock = Game1.player.team.buildLock;
            buildLock.RequestLock(() =>
            {
                var game = Game1.game1;
                var hostLocation = game.instanceGameLocation;
                try
                {
                    if (!stillAllowed() || farmer.currentLocation != farm || farmer.Tile != tile || farmer.FacingDirection != direction)
                    {
                        reply("Placement changed or is no longer allowed. Try again.");
                        return;
                    }

                    // Placement checks read the host map. Borrow it only for the synchronous build.
                    game.instanceGameLocation = farm;
                    if (farm.buildStructure("Cabin", data, point, Game1.player, out var building))
                    {
                        building.skinId.Value = skin == "Stone Cabin" ? null : skin;
                        reply($"Built a {skin} for {farmer.Name}.");
                    }
                    else
                        reply(Game1.content.LoadString("Strings\\UI:Carpenter_CantBuild"));
                }
                finally
                {
                    game.instanceGameLocation = hostLocation;
                    buildLock.ReleaseLock();
                }
            }, () => reply("Another building operation is in progress. Try again."));
        }
    }
}
