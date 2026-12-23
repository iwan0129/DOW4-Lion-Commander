# DOW4 Lion Commander — Warhammer 40,000: Dawn of War IV

A mod that brings **Lion El'Jonson** (Primarch of the Dark Angels) into
Space Marines skirmish battles in two ways:

- **Commander.** The Lion can be chosen in the Space Marines commander
  selection. When he is the commander, he gets the command point abilities of
  the other Space Marines commanders (for example Bombing Run, Terminator
  Reinforce, Global Combat and Global Reveal) in addition to the generic ones.
- **Chapter Keep unit.** The Lion is added to the **Space Marines Chapter Keep
  production panel**, so he can be produced as a unit.

The mod is a BepInEx 6 (IL2CPP) plugin. It resolves Lion's unit identifier and
icon from the game's loaded configuration metadata instead of fixed strings.

---

## Contents

- [Requirements](#requirements)
- [Installation (current source build)](#installation-current-source-build)
  - [Installing BepInEx (if missing)](#installing-bepinex-if-missing)
- [Usage](#usage)
- [Building from source](#building-from-source)
- [Tests and CI](#tests-and-ci)
- [Diagnostics](#diagnostics)
- [How it works (technical)](#how-it-works-technical)
- [Limitations and known issues](#limitations-and-known-issues)
- [License](#license)

---

## Requirements

- Warhammer 40,000: Dawn of War IV (Steam)
- [BepInEx 6.0.0-be.x](https://builds.bepinex.dev/projects/BepInEx_BepInEx) for Unity IL2CPP
  (if you don't have it yet, install it first — see "Installing BepInEx" below)

## Installation (current source build)

The existing 1.0.0 release predates the commander abilities and Chapter Keep
production behavior. Build from current source to use the behavior described
here; no existing release asset has been replaced.

1. Build the plugin from current source (see "Building from source").
2. Copy it into the plugins folder:
   `<SteamLibrary>\steamapps\common\DawnOfWar4\DawnOfWar4\BepInEx\plugins\LionCommander\LionCommander.dll`
   (create the `LionCommander` folder if it doesn't exist).
3. If you installed an earlier build as `BepInEx\plugins\LionUnit\LionUnit.dll`,
   delete that `LionUnit` folder so only one copy of the plugin is loaded.
4. Launch the game.

### Installing BepInEx (if missing)

1. Download `BepInEx_win_x64_6.0.0-be.*.zip` from builds.bepinex.dev.
2. Extract its contents into the game root:
   `<SteamLibrary>\steamapps\common\DawnOfWar4\DawnOfWar4\`
   (so a `BepInEx` folder appears next to `DawnOfWar4.exe`).
3. Launch the game once so `BepInEx\core` and `BepInEx\plugins` are generated.

## Usage

1. Launch the game → **Skirmish**.
2. Pick the **Space Marines** faction.
3. To play with the Lion as commander, pick **Lion El'Jonson** in the
   commander selection. His command point abilities appear in the usual
   ability panel during the battle.
4. With any commander, select the Space Marines Chapter Keep to find the Lion
   in its Production panel. He costs the same as the keep's most expensive
   existing unit option.

Factions other than the Space Marines do NOT get the Lion.

## Building from source

1. Requires the .NET SDK (the project targets `net6.0`; the solution file
   `LionCommander.slnx` needs an SDK from .NET 9 or newer, or open the
   `.csproj` directly).
2. In `src/LionCommander/LionCommander.csproj`, check `GameDir` — it points to
   `D:\SteamLibrary\steamapps\common\DawnOfWar4\DawnOfWar4\BepInEx`.
   Change it if your game lives on another drive.
3. `dotnet build src\LionCommander -c Release`
4. Copy `src\LionCommander\bin\Release\net6.0\LionCommander.dll` into
   `...\DawnOfWar4\BepInEx\plugins\LionCommander\`.

## Tests and CI

Run the isolated metadata-resolution, production-selection and
commander-ability tests with
`dotnet test tests\LionCommander.Tests\LionCommander.Tests.csproj -c Release`.
GitHub Actions runs these tests on pushes to `main` and pull requests. The full
plugin build still requires the local game's BepInEx interop assemblies, which
are not included in this repository or available on standard hosted runners.

## Diagnostics

The plugin logs to the BepInEx console window and to
`<...>\DawnOfWar4\BepInEx\LogOutput.log`. The key lines are logged at
`Message` level, so they show in white in the console:

- `[lion-commander] plugin loaded` — the plugin loaded.
- `[lion-commander] resolved Lion metadata` — the unit identifier and icon
  were found in the loaded game data.
- `[lion-commander] as commander the Lion inherits ...` — the other Space
  Marines commanders' abilities found in the game data, listed per commander.
  The game decides which of them it offers in a battle.
- `[lion-commander] added the Lion to the Space Marines commander list` and
  `Lion selected as commander for battle slot ...` — the commander selection
  works.
- `[lion-commander] Lion commander in slot ...: granted command point ability ...`
  — an ability of another Space Marines commander was granted to the Lion.
- `[lion-commander] Lion commander in slot ...: ability ... left to the game: ...`
  — an ability the plugin did not change, with the reason (for example, an
  ability every commander already has).
- `[lion-commander] added the Lion to Chapter Keep ... production` — the
  production option was registered in the battle.
- `[lion-commander] ... skipping the Lion production option` — the game data
  did not match what the resolver expected; the warning gives the reason.

If something doesn't work, check that log.

## How it works (technical)

- Inspects the game's loaded unit configuration for a unique Space Marine
  entry named **Lion El'Jonson**, then reads its current identifier and UI icon
  metadata.
- Adds the Lion to the Space Marines commander dropdown
  (`PlayerSlotViewModel.RefreshFactionHeroes`) and stores him as the chosen
  commander when he is picked (`PlayerSlotViewModel.OnFactionHeroChanged`).
- Hooks `StratagemSystem.RegisterStratagemToBattleSlot`. The game registers a
  commander-linked ability only when that commander is chosen for the battle
  slot. For a Lion slot, the hook counts the ability's Space Marines commander
  as chosen only while the game registers that ability, then restores the
  slot's chosen commanders. God Machines call-ins (`strat_gm_*`) are left alone.
- Recognizes the Chapter Keep's game-data name, `Headquarter`, only for the
  Space Marines faction, and adds a native Lion unit build option to its
  presentation data (`StructureData.UnitySystemData`).
- Hooks `ProductionSystem.RegisterProducer` so that when the Chapter Keep is
  registered in a battle, the same Lion build option is registered in the
  simulation. Its build cost and time are copied from the Chapter Keep's most
  expensive existing unit option.

## Limitations and known issues

- **Skirmish only.** Campaign missions and online/multiplayer modes are not
  covered and are untested.
- **Space Marines only.** Other factions and production buildings are not
  covered.
- **Patch compatibility is best-effort.** The unit identifier and icon are
  resolved from the current game data instead of fixed strings. If a patch
  changes the unit's display identity, metadata layout, production or ability
  APIs, or private UI hooks, the mod may safely skip the entry or need an
  update; compatibility with arbitrary future patches cannot be guaranteed.
- **Internal API.** It hooks internal game methods
  (`PlayerSlotViewModel.RefreshFactionHeroes`,
  `PlayerSlotViewModel.OnFactionHeroChanged`,
  `StratagemSystem.RegisterStratagemToBattleSlot` and
  `ProductionSystem.RegisterProducer`) and modifies loaded structure data.
  Refactors in a patch can break or silently disable the mod.
- **Unofficial.** Requires BepInEx, so it modifies the game folder. Uninstall
  by deleting `BepInEx\plugins\LionCommander`.

## License

MIT — see [LICENSE](LICENSE). Unofficial fan modification; not affiliated with
Sega, Games Workshop, or the Dawn of War IV team. All game trademarks belong to
their respective owners.