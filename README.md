# White Knuckle Archipelago

An [Archipelago](https://archipelago.gg) multiworld mod for White Knuckle.

This is a fork of [Makshime's mod](https://github.com/Makshime/White-Knuckle-Archipelago), updated for newer game versions. It is in beta, and the latest fixes have had little testing in game.

## What is randomized?

**Locations**
- Entering unique rooms
- Buying facility upgrades
- Challenge mode medals

**Items**
- Progressive buff perks (the basis for logic)
- Progressive perk machines, which unlock each region's perks
- Progressive trinket slots and trinket unlocks
- Room progression unlocks
- Access to each challenge mode and the Training Sector
- Facility upgrades
- Filler: roaches, starting roaches and facility credits

## Install

1. Install [BepInEx 5.4.23.6](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) (win x64) into the folder with `White Knuckle.exe`, then launch the game once and close it.
2. Download the mod zip from the [releases page](../../releases) and extract it into `BepInEx\plugins`.
3. Whoever generates the multiworld also needs `whiteknuckle.apworld` from the same release, installed like any custom APWorld.
4. Create your YAML with the Options Creator in the Archipelago Launcher.

Use the mod and APWorld from the same release.

## Playing

Open the console with `shift` + `~`.

| Command                              | What it does                                                        |
| ------------------------------------ | ------------------------------------------------------------------- |
| `connect <server> <name> [password]` | Connect to a server. With no arguments it reuses your last details. |
| `disconnect`                         | Disconnect from the server                                          |
| `say <message>`                      | Send a message to the server                                        |
| `changeclientoptions`                | Change client settings, such as deathlink or free disk vendors      |
| `resetclientoptions`                 | Go back to the settings from your YAML                              |

## Known issues

- Reconnecting can grant some items twice, such as roaches and facility credits
- `Global: Perk Oversupply` does nothing yet

## Help

If something breaks, send `BepInEx\LogOutput.log`, copied before you launch the game again.
