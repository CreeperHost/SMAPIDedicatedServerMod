using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Locations;
using StardewValley.Objects;
using System;
using System.Collections.Generic;

namespace DedicatedServer.MessageCommands
{
    internal sealed class DemolishCommand
    {
        private record Request(Building Building, long Expires);
        private readonly Dictionary<(bool Console, long Id), Request> pending = new();

        public void Clear() => pending.Clear();
        public bool AwaitingReply(long id) => pending.ContainsKey((false, id));

        public void Forget(long id)
        {
            pending.Remove((true, id));
            pending.Remove((false, id));
        }

        private static Building Facing(Farmer farmer, Farm farm)
        {
            if (farmer.currentLocation != farm)
                return null;
            var tile = farmer.Tile;
            switch (farmer.FacingDirection)
            {
                case 1: tile.X++; break;
                case 2: tile.Y++; break;
                case 3: tile.X--; break;
                default: tile.Y--; break;
            }
            foreach (var building in farm.buildings)
                if (building.occupiesTile(tile))
                    return building;
            return null;
        }

        public void Run(Farmer farmer, bool console, string command, Action<string> reply, Func<bool> stillAllowed)
        {
            var key = (Console: console, Id: farmer.UniqueMultiplayerID);
            pending.Remove(key, out var request);
            if (command is "yes" or "no")
            {
                if (request == null || Environment.TickCount64 >= request.Expires)
                {
                    reply("No current demolition request.");
                    return;
                }
                if (command == "no")
                {
                    reply("Demolition cancelled.");
                    return;
                }
            }

            if (farmer.currentLocation is not Farm farm || Facing(farmer, farm) is not Building building)
            {
                reply("The farmer must stand next to a building on the farm and face it.");
                return;
            }
            if (command == "yes" && request.Building != building)
            {
                reply("The selected building changed. Request demolition again.");
                return;
            }
            if (GetDemolitionError(building, farm) is string error)
            {
                reply(error);
                return;
            }
            bool owned = building.GetIndoors() is Cabin cabin && cabin.HasOwner && cabin.owner.isCustomized.Value;
            if (command == "demolish" && (console || owned))
            {
                pending[key] = new Request(building, Environment.TickCount64 + 30000);
                string prompt = console ? $"/yes #{key.Id} or /no #{key.Id}" : "yes or no";
                string warning = owned ? " Removing this cabin deletes its farmhand." : "";
                reply($"Remove {building.buildingType.Value} at ({building.tileX.Value}, {building.tileY.Value})?{warning} Reply {prompt} within 30 seconds.");
                return;
            }
            Destroy(farmer, building, farm, reply, stillAllowed);
        }

        /// <summary>Check permanent structures and the minimum buildings required by the farm.</summary>
        internal static string GetDemolitionError(Building building, Farm farm)
        {
            var data = building.GetData();
            var type = building.buildingType.Value;
            if (data == null || data.BuildCost < 0
                || (type == "Farmhouse" && building.HasIndoorsName("FarmHouse"))
                || (type == "Greenhouse" && building.HasIndoorsName("Greenhouse")))
            {
                return "This building can't be demolished.";
            }

            // 1.6 also requires the farm to retain at least one pet bowl.
            if ((type == "Shipping Bin" || type == "Pet Bowl") && !farm.HasMinBuildings(type, 2))
            {
                return "Can't demolish the last " + type.ToLowerInvariant() + ".";
            }

            return null;
        }

        private static void Destroy(Farmer farmer, Building building, Farm f, Action<string> reply, Func<bool> stillAllowed)
        {
            Game1.player.team.demolishLock.RequestLock(() =>
            {
                if (!stillAllowed() || Facing(farmer, f) != building)
                {
                    reply("The target changed or demolition is no longer allowed.");
                    return;
                }
                if (GetDemolitionError(building, f) is string error)
                {
                    reply(error);
                    return;
                }
                var interior = building.GetIndoors();
                if (building.daysOfConstructionLeft.Value > 0 || building.daysUntilUpgrade.Value > 0)
                {
                    reply(Game1.content.LoadString("Strings\\UI:Carpenter_CantDemolish_DuringConstruction"));
                }
                else if (interior is AnimalHouse animalHouse && animalHouse.animalsThatLiveHere.Count > 0)
                {
                    reply(Game1.content.LoadString("Strings\\UI:Carpenter_CantDemolish_AnimalsHere"));
                }
                else if (interior != null && interior.farmers.Any())
                {
                    reply(Game1.content.LoadString("Strings\\UI:Carpenter_CantDemolish_PlayerHere"));
                }
                else
                {
                    if (interior is Cabin cabin)
                    {
                        foreach (Farmer allFarmer in Game1.getAllFarmers())
                        {
                            if (allFarmer.currentLocation != null && allFarmer.currentLocation.Name == cabin.GetCellarName())
                            {
                                reply(Game1.content.LoadString("Strings\\UI:Carpenter_CantDemolish_PlayerHere"));
                                return;
                            }
                        }
                    }

                    if (interior is Cabin occupiedCabin && occupiedCabin.IsOwnerActivated)
                    {
                        reply(Game1.content.LoadString("Strings\\UI:Carpenter_CantDemolish_FarmhandOnline"));
                    }
                    else
                    {
                        building.BeforeDemolish();
                        Chest chest = null;
                        if (interior is Cabin demolishedCabin)
                        {
                            List<Item> list = demolishedCabin.demolish();
                            if (list.Count > 0)
                            {
                                chest = new Chest(playerChest: true);
                                chest.fixLidFrame();
                                chest.Items.OverwriteWith(list);
                            }
                        }

                        if (f.destroyStructure(building))
                        {
                            _ = building.tileY.Value;
                            _ = building.tilesHigh.Value;
                            Game1.flashAlpha = 1f;
                            building.showDestroyedAnimation(Game1.getFarm());
                            reply("Demolished " + building.buildingType.Value + ".");
                            Utility.spreadAnimalsAround(building, f);
                            if (chest != null)
                            {
                                f.objects[new Vector2(building.tileX.Value + building.tilesWide.Value / 2, building.tileY.Value + building.tilesHigh.Value / 2)] = chest;
                            }
                        }
                        else
                            reply("The building could not be demolished.");
                    }
                }
            }, () => reply(Game1.content.LoadString("Strings\\UI:Carpenter_CantDemolish_LockFailed")));
        }
    }
}
