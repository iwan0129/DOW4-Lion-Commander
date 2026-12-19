# Lion El'Jonson Chapter Keep Production — Warhammer 40,000: Dawn of War IV

A mod that adds **Lion El'Jonson** (Primarch of the Dark Angels) to the
**Space Marines Chapter Keep production panel** in skirmish mode. He is not
added to the commander/hero selection list.

The mod is a BepInEx 6 (IL2CPP) plugin. It resolves Lion's unit identifier and
icon from the game's loaded configuration metadata, then adds a production
option only while a Space Marines Chapter Keep is selected.

## Requirements

- Warhammer 40,000: Dawn of War IV (Steam)
- [BepInEx 6.0.0-be.x](https://builds.bepinex.dev/projects/BepInEx_BepInEx) for Unity IL2CPP
  (if you don't have it yet, install it first — see "Installing BepInEx" below)

## Installation (current source build)

The existing 1.0.0 release predates the Chapter Keep production behavior.
Build from current source to use the unit-production behavior described here;
no existing release asset has been replaced.

1. Build the plugin from current source (see "Building from source").
2. Copy it into the plugins folder:
   `<SteamLibrary>\steamapps\common\DawnOfWar4\DawnOfWar4\BepInEx\plugins\LionUnit\LionUnit.dll`
   (create the `LionUnit` folder if it doesn't exist).
3. Launch the game.

### Installing BepInEx (if missing)

1. Download `BepInEx_win_x64_6.0.0-be.*.zip` from builds.bepinex.dev.
2. Extract its contents into the game root:
   `<SteamLibrary>\steamapps\common\DawnOfWar4\DawnOfWar4\`
   (so a `BepInEx` folder appears next to `DawnOfWar4.exe`).
3. Launch the game once so `BepInEx\core` and `BepInEx\plugins` are generated.

## Usage

1. Launch the game → **Skirmish**.
2. Pick the **Space Marines** faction.
3. Start the battle with the normal commander selection.
4. Select the Space Marines Chapter Keep to find the Lion in its Production
   panel. He costs the same as the keep's most expensive existing unit option.

Factions without Space Marine heroes (e.g. Orks) will NOT get the Lion.

## Building from source

1. Requires the .NET SDK (the project targets `net6.0`; the solution file
   `LionUnit.slnx` needs an SDK from .NET 9 or newer, or open the
   `.csproj` directly).
2. In `src/LionUnit/LionUnit.csproj`, check `GameDir` — it points to
   `D:\SteamLibrary\steamapps\common\DawnOfWar4\DawnOfWar4\BepInEx`.
   Change it if your game lives on another drive.
3. `dotnet build -c Release`
4. Copy `bin\Release\net6.0\LionUnit.dll` into
   `...\DawnOfWar4\BepInEx\plugins\LionUnit\`.

## Tests and CI

Run the isolated metadata-resolution and production-selection tests with
`dotnet test tests\LionUnit.Tests\LionUnit.Tests.csproj -c Release`.
GitHub Actions runs these tests on pushes to `main` and pull requests. The full
plugin build still requires the local game's BepInEx interop assemblies, which
are not included in this repository or available on standard hosted runners.

## Diagnostics

The plugin logs to `<...>\DawnOfWar4\BepInEx\LogOutput.log`:

- `[lion-unit] plugin loaded` — the plugin loaded.
- `[lion-unit] resolved Lion metadata` — the unit identifier and icon were
  found in the loaded game data.
- `[lion-unit] removed the Lion from a saved commander selection` — an old
  saved Lion commander selection was cleared.
- `[lion-unit] ... skipping the Lion production option` — the game data did not match
  what the resolver expected; the warning gives the reason.

If something doesn't work, check that log.

## How it works (technical)

- Removes Lion from the commander dropdown and clears the Lion identifier from
  a saved commander selection when the setup screen refreshes.
- Recognizes the Chapter Keep's game-data name, `Headquarter`, only for the
  Space Marines faction; the in-game panel title is localized separately.
- Adds a native Lion unit build option to the Chapter Keep's presentation
  data (`StructureData.UnitySystemData`), which the production panel uses to
  build its tiles.
- Hooks `ProductionSystem.RegisterProducer` so that when the Chapter Keep is
  registered in a battle, the same Lion build option is registered in the
  simulation. Its build cost and time are copied from the Chapter Keep's most
  expensive existing unit option.
- Inspects the game's loaded unit configuration for a unique Space Marine
  entry named **Lion El'Jonson**, then reads its current identifier and UI icon
  metadata before adding the Chapter Keep production option.

## Limitations and known issues

- **Skirmish only.** The setup-screen hook removes Lion from the skirmish
  commander list and clears old saved Lion selections. Campaign missions and
  online/multiplayer modes are not covered and are untested.
- **Production panel.** The Lion option is available from the Space Marines
  Chapter Keep in skirmish. Other factions and production buildings are not
  covered. The commander/hero selection remains entirely game-controlled.
- **Patch compatibility is best-effort.** The unit identifier and icon are
  resolved from the current game data instead of fixed strings. If a patch
  changes the unit's display identity, metadata layout, production APIs, or
  private UI hooks, the mod may safely skip the entry or need an update;
  compatibility with arbitrary future patches cannot be guaranteed.
- **Internal API.** It hooks internal game methods
  (`PlayerSlotViewModel.RefreshFactionHeroes` and
  `ProductionSystem.RegisterProducer`) and modifies loaded structure data.
  Refactors in a patch can break or silently disable the mod.
- **Unofficial.** Requires BepInEx, so it modifies the game folder. Uninstall
  by deleting `BepInEx\plugins\LionUnit`.

## License

MIT — see [LICENSE](LICENSE). Unofficial fan modification; not affiliated with
Sega, Games Workshop, or the Dawn of War IV team. All game trademarks belong to
their respective owners.