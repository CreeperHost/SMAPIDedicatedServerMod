using System;
using System.Globalization;

namespace DedicatedServer.Config
{
    public class ModConfig
    {
        public string FarmName { get; set; } = "Stardew";

        // From zero to the game's player limit minus one (normally seven).
        public int StartingCabins { get; set; } = 1;

        // Options are "nearby" or "separate"
        public string CabinLayout { get; set; } = "separate";
        
        // Options are "normal", "75%", "50%", or "25%"
        public string ProfitMargin { get; set; } = "normal";

        // Options are "shared" or "separate"
        public string MoneyStyle { get; set; } = "shared";

        // Built-in names: standard, riverland, forest, hilltop, wilderness,
        // fourcorners, beach, meadowlands. AdditionalFarms IDs are also accepted.
        public string FarmType { get; set; } = "standard";

        // Options are "normal" or "remixed".
        public string CommunityCenterBundles { get; set; } = "normal";
        
        public bool GuaranteeYear1Completable { get; set; } = false;

        // Options are "normal" or "remixed".
        public string MineRewards { get; set; } = "normal";

        public bool SpawnMonstersOnFarmAtNight { get; set; } = false;

        public ulong? RandomSeed { get; set; } = null;

        public bool AcceptPet = true; // By default, accept the pet (of course).
        
        // Nullable. Must not be null if AcceptPet is true. Options are "dog" or "cat".
        public string PetSpecies { get; set; } = "dog";

        // Nullable. Must not be null if AcceptPet is true. Starting breed ID (0-4 in vanilla).
        public int? PetBreed { get; set; } = 0;

        // Nullable. Must not be null if AcceptPet is true. Any string.
        public string PetName { get; set; } = "Stella";

        // Options are "Mushrooms" or "Bats" (case-insensitive)
        public string MushroomsOrBats { get; set; } = "Mushrooms";

        // Enables the crop saver
        public bool EnableCropSaver = true;

        // Configures the automated host to purchase a Joja membership once available,
        // committing to the Joja route and removing the community center.
        public bool PurchaseJojaMembership = false;

        // Changes farmhands permissions to move buildings from the Carpenter's Shop.
        // Is set each time the server is started and can be changed in the game.
        // "off" to entirely disable moving buildings.
        // "owned" to allow farmhands to move buildings that they purchased.
        // "on" to allow moving all buildings.
        public string MoveBuildPermission { get; set; } = "off";

        // Stardew uses 24:xx and 25:xx after midnight. Keep the config in local clock time.
        internal const string DefaultBedtime = "01:30";
        private string hostBedtime = DefaultBedtime;
        public string HostBedtime
        {
            get => hostBedtime;
            set
            {
                hostBedtime = value;
                Bedtime = ParseBedtime(value);
            }
        }
        internal int Bedtime { get; private set; } = ParseBedtime(DefaultBedtime);

        internal static int ParseBedtime(string value)
        {
            if (!TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
                || time.Minute % 10 != 0 || time.Hour is >= 2 and < 6)
                return -1;
            return (time.Hour < 2 ? time.Hour + 24 : time.Hour) * 100 + time.Minute;
        }

        public string DefaultGroup { get; set; } = "Guest";
        public PermissionGroup[] PermissionGroups { get; set; } = PermissionGroup.Defaults();
        public PlayerGroup[] PlayerGroups { get; set; } = Array.Empty<PlayerGroup>();
    }
}
