using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley.Buildings;
using StardewValley.Locations;
using StardewValley.Objects;

namespace StardewModdingAPI
{
    internal class CommandRegistry
    {
        private readonly Dictionary<string, Action<string, string[]>> commands = new();
        public void Add(string name, string description, Action<string, string[]> handler) => commands.Add(name, handler);
        public void Send(string line)
        {
            var args = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            commands[args[0]](args[0], args[1..]);
        }
    }
    internal class ConsoleLog : IMonitor
    {
        public readonly List<string> Messages = new();
        public void Log(string message, LogLevel level) => Messages.Add(message);
    }
}

namespace Microsoft.Xna.Framework
{
    internal record struct Vector2(int X, int Y);
}

namespace StardewValley
{
    internal static partial class Game1
    {
        public static readonly List<(long Id, string Text)> Replies = new();
        public static readonly LocalizedContentManager content = new();
        public static Game game1;
        public static float flashAlpha;
        public static IEnumerable<Farmer> getAllFarmers() => otherFarmers.Values.Append(player);
    }
    internal class Game { public GameLocation instanceGameLocation; }

    // Tests can delay the lock callback past a permission change or disconnect.
    internal class GameLock
    {
        public bool Delayed, Released;
        public Action Pending;
        public void RequestLock(Action run, Action failed)
        {
            if (Delayed) Pending = run;
            else run();
        }
        public void ReleaseLock() => Released = true;
    }

    internal partial class Farmer
    {
        public string Name;
        public GameLocation currentLocation;
        public Vector2 Tile;
        public readonly Net<bool> isCustomized = new();
        public readonly GameLock buildLock = new(), demolishLock = new();
    }

    internal partial class Farm
    {
        public readonly Dictionary<Vector2, Chest> objects = new();
        public bool HasMinBuildings(string type, int minimum) => buildings.Count(b => b.buildingType.Value == type) >= minimum;
        public bool buildStructure(string type, BuildingData data, Vector2 point, Farmer owner, out Building building)
        {
            building = new Building(new Cabin());
            building.tileX.Value = point.X;
            building.tileY.Value = point.Y;
            buildings.Add(building);
            return true;
        }
        public bool destroyStructure(Building building) => buildings.Remove(building);
    }
    internal static partial class Utility
    {
        public static void spreadAnimalsAround(Building building, Farm farm) { }
    }
}

namespace StardewValley.Buildings
{
    internal class BuildingData
    {
        public int BuildCost { get; set; }
        public Vector2 Size => new(5, 3);
    }

    internal class Building
    {
        private readonly GameLocation indoors;
        public Building(GameLocation indoors) => this.indoors = indoors;
        public readonly Net<string> buildingType = new() { Value = "Cabin" }, skinId = new();
        public readonly Net<int> tileX = new(), tileY = new(), tilesHigh = new() { Value = 3 }, tilesWide = new() { Value = 5 };
        public readonly Net<int> daysOfConstructionLeft = new(), daysUntilUpgrade = new();
        public BuildingData GetData() => new();
        public static bool TryGetData(string name, out BuildingData data) { data = new(); return true; }
        public GameLocation GetIndoors() => indoors;
        public bool HasIndoorsName(string name) => indoors?.Name == name;
        public bool occupiesTile(Vector2 tile) => tile.X >= tileX.Value && tile.Y >= tileY.Value
            && tile.X < tileX.Value + tilesWide.Value && tile.Y < tileY.Value + tilesHigh.Value;
        public void BeforeDemolish() { }
        public void showDestroyedAnimation(Farm farm) { }
    }
}

namespace StardewValley.Locations
{
    internal partial class Cabin
    {
        public bool HasOwner => owner != null;
        public Farmer owner;
        public bool IsOwnerActivated { get; set; }
        public string GetCellarName() => "Cellar";
        public List<Item> demolish() => new();
    }
    internal class AnimalHouse : GameLocation
    {
        public readonly List<long> animalsThatLiveHere = new();
    }
}

namespace StardewValley.Objects
{
    internal partial class Chest
    {
        public Chest(bool playerChest = false) { }
        public void fixLidFrame() { }
        public Chest Items => this;
        public void OverwriteWith(List<Item> items) { }
    }
}
