# SMAPI Dedicated Server Mod for Stardew Valley
This is a port of https://github.com/ObjectManagerManager/SMAPIDedicatedServerMod

This mod provides a dedicated (headless) server for Stardew Valley, powered by SMAPI. It turns the host farmer into an automated bot to facilitate multiplayer gameplay.

## Configuration File
Upon running SMAPI with the mod installed for the first time, a `config.json` file will be generated in the mod's folder. This file specifies which farm will be loaded on startup, farm creation options, host automation details, and other mod configuration options. Default values will be provided, which can then be modified. Here is an overview of the available settings:

### Startup options

- `FarmName`: The name of the farm. If a farm with this name exists, it will automatically be loaded and hosted for co-op. Otherwise, a new farm will be created using the specified farm creation options and then hosted for co-op.

### Farm Creation Options

- `StartingCabins` sets how many cabins a new farm has. Use zero through the game's player limit minus one, normally seven.
- `CabinLayout`: Specifies the starting cabin layout. Options are "nearby" or "separate".
- `ProfitMargin`: The farm's profit margin. Options are "normal", "75%", "50%", and "25%".
- `MoneyStyle`: Determines whether money is shared or separate among farmers. Options are "shared" or "separate".
- `FarmType` accepts standard, riverland, forest, hilltop, wilderness, fourcorners, beach, meadowlands or an AdditionalFarms ID.
- `CommunityCenterBundles`: The community center bundle type. Options are "normal" or "remixed".
- `GuaranteeYear1Completable`: Set to `true` or `false` to determine if the community center should be guaranteed completable during the first year.
- `MineRewards`: The mine rewards type. Options are "normal" or "remixed".
- `SpawnMonstersOnFarmAtNight`: Set to `true` or `false` to determine if monsters should spawn on the farm at night.
- `RandomSeed`: An optional integer specifying the farm's random seed.

### Host Automation Options

- `AcceptPet`: Set to `true` or `false` to determine if the farm pet should be accepted.
- `PetSpecies`: The desired pet species. Options are "dog" or "cat". Irrelevant if `AcceptPet` is `false`.
- `PetBreed` selects a starting breed for the chosen species, normally 0 through 4.
- `PetName`: The desired pet name. Irrelevant if `AcceptPet` is `false`.
- `MushroomsOrBats`: Choose between the mushroom or bat cave. Options are "mushrooms" or "bats" (case insensitive).
- `PurchaseJojaMembership`: Set to `true` or `false` to determine if the automated host should "purchase" (acquire for free) a Joja membership when available, committing to the Joja route. Defaults to `false`.

### Additional Options

- `EnableCropSaver`: Set to `true` or `false` to enable or disable the crop saver feature. When enabled, seasonal crops planted by players and fully grown before the season's end are guaranteed to give at least one more harvest before dying. For example, a spring crop planted by a player and fully grown before Summer 1 will not die immediately on Summer 1. Instead, it'll provide exactly one more harvest, even if it's a crop that ordinarily produces multiple harvests. Defaults to `true`.

### Host bedtime

`HostBedtime` defaults to `"01:30"`. Use a 24-hour clock in ten-minute steps from `06:00` through midnight to `01:50`. Invalid values produce a warning and fall back to 01:30. The host joins the sleep check at bedtime or earlier if every farmhand is ready. Farmhands still choose when to sleep.

## Farmhand commands

Send these commands to the host by private message. Cast festival votes (`start` and `cancel`) in public chat.

| Private message | Action | Group switch |
| --- | --- | --- |
| `pause`, `pause on`, `pause off` | Toggle, pause or resume the clock | `Pause` |
| `build stone_cabin`, `build plank_cabin`, `build log_cabin` | Build in front of your farmer on the farm | `Build` |
| `demolish` | Remove the building directly in front of you. Owned cabins require a private `yes` or `no` | `Demolish` |
| `mbp off`, `mbp owned`, `mbp on` | Set `MoveBuildPermission` to move no buildings, only your own, or all buildings | `MoveBuildPermission` |

`MoveBuildPermission` and `movepermissiong` remain aliases for `mbp`. The movement setting defaults to `off`. Restricting who can change it is a separate choice.

### Permission groups

Each farmhand uses one group. New farms start with `Guest` as the default. Change the switches on a group to affect all its members. There are no individual grants, inherited permissions or special rights tied to group names.

| Starting group | Private commands |
| --- | --- |
| `Guest` | None |
| `Member` | Pause and build |
| `Moderator` | Pause, build and demolish |
| `Admin` | Pause, build, demolish and change building movement permissions |

Only the server console can manage groups or change bedtime. Even an Admin farmhand cannot do that by private message.

In `Mods/DedicatedServer/config.json`, `PermissionGroups` contains rows with a `Name` and four switches. `DefaultGroup` applies to every unassigned farmhand. Each row in `PlayerGroups` assigns one signed farmhand ID to a group. An explicit assignment stays in place when the default changes. Remove the row to follow the default again.

For example, this excerpt gives one farmhand permission to build. It replaces the preset groups with two custom rows.

```json
{
  "PermissionGroups": [
    { "Name": "Guest", "Pause": false, "Build": false, "Demolish": false, "MoveBuildPermission": false },
    { "Name": "Builder", "Pause": false, "Build": true, "Demolish": false, "MoveBuildPermission": false }
  ],
  "DefaultGroup": "Guest",
  "PlayerGroups": [
    { "FarmerId": "-1234567890123456789", "Group": "Builder" }
  ]
}
```

In the panel, edit the permission groups table, enter a default group name and add a row for each farmhand with a different assignment. Use `/players all` to look up IDs, including offline farmhands. Copy the ID without the console's `#` prefix, keeping any minus sign. Keep IDs in quotes when editing JSON. Access follows the farmhand slot in this save, including when its name changes. Anyone who can use that slot has its permissions.

Group names use 1–32 ASCII letters, digits, underscores or dashes and start with a letter or digit. Names must be unique ignoring case. When renaming a group in the editor, update its references in the same edit. A duplicate name, duplicate or invalid ID, or missing group disables private commands until corrected. The server console remains available.

**Upgrades** — Start 2.1.0 once before editing an existing configuration in the panel. Existing group settings take priority. Otherwise, if the file contains `Password` or `PasswordProtected`, even with a blank or null value, all farmhands start in `Guest`. Use `/players all` and `/group assign` to grant access to individual farmhands.

Without those password settings, a complete config from 2.0.0 or 2.0.1 keeps the previous access by assigning `Admin` to unassigned farmhands, including permission to demolish buildings. Use `/group default Guest` to restrict them. New and partial configs default to `Guest`, even if they specify `MoveBuildPermission`. If earlier per-command rules are present, only the specified permissions carry over.

**On shared servers, consider restricting demolition and permission changes before opening the farm.** Removing an owned cabin deletes its farmhand. Unowned buildings can be removed immediately by an authorised private command.

## SMAPI and panel console

Enter slash commands directly on stdin with SMAPI console input enabled. The console is trusted. Bedtime and access administration are console-only. Changes to bedtime, access and movement permissions take effect immediately and are written to `config.json`. Stop the server before editing the file directly or through the panel, then start it to apply the changes. Refresh the editor after console changes so a stale form cannot overwrite them.

| Console input | Effect |
| --- | --- |
| `/players` | List online farmhands, IDs and effective groups. Use an exact online name including spaces, or `#123` to distinguish duplicate names. |
| `/players all` | Include offline farmhands from the current save. Use their IDs to assign groups while they are away. |
| `/bedtime` or `/bedtime 23:40` | Read or change the host's bedtime. |
| `/group` | List groups, their commands and the default group. |
| `/group create Builders` | Create a group with all switches off. |
| `/access Builders` | Show the group's current permissions. |
| `/access Builders build on` | Switch a command on or off for the group. Keys are `pause`, `build`, `demolish` and `mbp`. |
| `/group assign Builders Alex` | Assign or move Alex to Builders. Use `#123` in place of a name for an offline farmhand. |
| `/group clear #123` | Remove the assignment. This farmhand now follows the default group. |
| `/group default Guest` | Change the group for all unassigned farmhands. |
| `/group remove Builders` | Remove an unused group. Change the default and move or clear its members first. |
| `/pause`, `/pause on`, `/pause off` | Control the clock. An empty farm pauses automatically after transitions finish. |
| `/mbp owned` or `/movebuildpermission owned` | Set movement permissions to `off`, `owned` or `on`. |
| `/build log_cabin Alex` | Use the chosen online farmer's position and facing. All three cabin types work. |
| `/demolish Alex` | Preview the targeted building. Confirm with `/yes Alex` or cancel with `/no Alex` within 30 seconds. |

Console and private confirmations are separate. Moving to a different target, leaving the farm session, changing groups or permissions or starting a new day invalidates the request. Pause and building commands are rejected during overnight saves, festivals and weddings. Retry after the transition.

The panel reads `.playerlist.json` in the game directory. The mod writes a names-only snapshot such as `{"players":["Alex","Sam"]}` and clears it when the host exits normally. Use `/players all` in the server console to see IDs and groups.

## Running the Server on Linux Without GUI

This mod can be run without the use of a GUI. To start the game, you must enter the following command:

```bash
xvfb-run -a "$HOME/GOG Games/Stardew Valley/game/StardewModdingAPI"
```

You can shut down the server from the started terminal session by pressing `Control-C`.
From another terminal session, you can send `Control-C` with `kill -SIGINT ....`.

```bash
ps -aux | grep StardewModdingAPI
kill -SIGINT ....
```

## Development

If Stardew Valley was not installed in the default path, the installation path must be added to the project file `DedicatedServer.csproj`. Add the path with the tag `GamePath` to the `PropertyGroup`. Depending on the path, it should look something like this:

```text
  <PropertyGroup>
    <TargetFramework>net6.0</TargetFramework>
    <GamePath>D:\SteamLibrary\steamapps\common\Stardew Valley</GamePath>
  </PropertyGroup>
```

### Testing host automation

Run the regression tests with the .NET 6 runtime and a compatible SDK.

```sh
dotnet test DedicatedServer.Tests/DedicatedServer.Tests.csproj --configuration Release
```

The tests run the host automation against simulated game state and menu callbacks. They don't require a game installation.

For an in-game check, run a local Stardew Valley 1.6.15 host with SMAPI 4.5.2, a disposable farm and two cabins. Connect two unmodded PC clients over LAN.

1. Ship an item and sleep. Keep one client on the earnings screen for 30 seconds. Confirm both clients regain control the next morning and the date advances once.
2. Repeat with an empty shipping bin, with unread mail and with a host level-up. Check the saved date and inventory after restarting the host.
3. Cancel sleep and retry. Disconnect both clients during the overnight menus, then reconnect and confirm the empty farm paused after saving.
4. On a festival day, cancel and retry entry, vote to start, and leave together. Check that the host joins each ready check once.
