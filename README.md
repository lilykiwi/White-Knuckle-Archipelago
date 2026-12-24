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

## Building

You need the .NET SDK and White Knuckle. If the game is not in the default Steam folder on `C:`, set a `GameDir` environment variable to the folder with `White Knuckle.exe`.

```powershell
dotnet build WKRando.csproj -c Release
```

The mod is `bin\Release\netstandard2.1\WKRando.dll`. Use `-c Debug` instead for a build with extra `Trace` logging, which can fill the log quickly. To install it you also need the `Assets` folder (as `BepInEx\plugins\WKRando\Assets`) and `Archipelago.MultiClient.Net.dll`, found in `%USERPROFILE%\.nuget\packages\archipelago.multiclient.net\6.7.1\lib\netstandard2.0`.

## Testing

You need Python 3 and Archipelago 0.6.7 installed in `C:\ProgramData\Archipelago`.

Check that the mod handles every item and location id:

```powershell
python tests/check_ids.py
```

Package the APWorld into `custom_worlds`, replacing any copy already there:

```powershell
python tests/build_apworld.py
```

Then generate test worlds across the goal and mode options:

```powershell
python tests/generate_worlds.py
```

These tests don't run the game.

## Help

If something breaks, [open an issue](../../issues/new) and attach:

- the game log, `BepInEx\LogOutput.log`, copied before you launch the game again
- the APWorld log from whoever generated the world, the newest `Generate` file in `C:\ProgramData\Archipelago\logs`
