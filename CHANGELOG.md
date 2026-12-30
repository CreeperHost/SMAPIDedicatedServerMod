## [2.1.0]

- Give each farmhand one permission group for private pause, build, demolish and building-permission commands. New and partial configurations default to Guest with all four disabled.
- Existing group settings take priority. On first migration, either legacy key (`Password` or `PasswordProtected`) defaults farmhands to Guest, even if blank or null. Complete 2.0.0 and 2.0.1 configurations without those keys retain Admin access, including demolition. Use `/group default Guest` to restrict unassigned farmhands.
- Manage groups with `/group` and `/access`. Save changes to JSON and look up offline farmhand IDs with `/players all`. Keep the live panel list limited to online names.
- Set the host's bedtime with `HostBedtime` or `/bedtime`. The host goes to bed at 01:30 by default and joins earlier when everyone is ready.
- Add SMAPI console commands for player lookup, permissions and hosting. Require a separate, time-limited console confirmation for each demolition.
- Open mail one letter at a time after the host regains control. Skip empty mailboxes so they can't interrupt the shipping screen.
- Finish overnight menus, weddings and festivals when the last farmhand disconnects. Pause the empty farm once the transition is over.
- Prevent repeated sleep requests and overlapping warps. Use the game's ready checks for festival entry, exit and cancellation.
- Collect mail attachments and quests, send inventory overflow to Lost and Found, and choose the first offered profession on host level-ups.
- Apply pet and cave settings only to their own questions. Start festival voting once the festival is underway.

## [2.0.1]

Fixed an issue that could leave farmhands on a black screen after sleeping. The host now waits for the overnight transition to finish before starting morning chores.

## [2.0.0]

Port the mod to Stardew Valley 1.6.15 and SMAPI 4.5.2, targeting .NET 6.
