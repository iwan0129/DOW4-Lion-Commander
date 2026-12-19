# Lion El'Jonson Commander — Warhammer 40,000: Dawn of War IV

A mod that makes **Lion El'Jonson** (Primarch of the Dark Angels) selectable as
a **commander (hero)** for the **Space Marines** faction in **skirmish** mode
and adds him to the Space Marines Chapter Keep production panel.

The mod is a BepInEx 6 (IL2CPP) plugin. It hooks
`PlayerSlotViewModel.RefreshFactionHeroes` (Harmony postfix) and appends the
Lion to the Space Marines available-heroes list, resolving the unit identifier
and icon from the game's loaded configuration metadata. Its
`OnFactionHeroChanged` prefix handles the injected Lion separately from the
game's original dropdown handler, then stores the resolved identifier in the
matching battle setup slot.

## Requirements

- Warhammer 40,000: Dawn of War IV (Steam)
- [BepInEx 6.0.0-be.x](https://builds.bepinex.dev/projects/BepInEx_BepInEx) for Unity IL2CPP
  (if you don't have it yet, install it first — see "Installing BepInEx" below)

## Installation (prebuilt DLL)

1. Download and extract the `LionCommander-1.0.0.zip` asset from the
   [releases page](../../releases) (or build it yourself, see "Building from
   source").
2. Copy it into the plugins folder:
   `<SteamLibrary>\steamapps\common\DawnOfWar4\DawnOfWar4\BepInEx\plugins\LionCommander\LionCommander.dll`
   (create the `LionCommander` folder if it doesn't exist).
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
3. Open the commander dropdown — you will see the **Lion / Primarch** with the
   Dark Angels Primarch icon.
4. Select him and start the battle — the Lion spawns as your hero/commander.
5. Select the Chapter Keep to find the Lion in its Production panel.

Factions without Space Marine heroes (e.g. Orks) will NOT get the Lion.

## Building from source

1. Requires the .NET SDK (the project targets `net6.0`; the solution file
   `LionCommander.slnx` needs an SDK from .NET 9 or newer, or open the
   `.csproj` directly).
2. In `src/LionCommander/LionCommander.csproj`, check `GameDir` — it points to
   `D:\SteamLibrary\steamapps\common\DawnOfWar4\DawnOfWar4\BepInEx`.
   Change it if your game lives on another drive.
3. `dotnet build -c Release`
4. Copy `bin\Release\net6.0\LionCommander.dll` into
   `...\DawnOfWar4\BepInEx\plugins\LionCommander\`.

## Tests and CI

Run the isolated metadata-resolution and slot-selection tests with
`dotnet test tests\LionCommander.Tests\LionCommander.Tests.csproj -c Release`.
GitHub Actions runs these tests on pushes to `main` and pull requests. The full
plugin build still requires the local game's BepInEx interop assemblies, which
are not included in this repository or available on standard hosted runners.

## Diagnostics

The plugin logs to `<...>\DawnOfWar4\BepInEx\LogOutput.log`:

- `[lion-cmdr] plugin loaded` — the plugin loaded.
- `[lion-cmdr] resolved Lion metadata` — the unit identifier and icon were
  found in the loaded game data.
- `[lion-cmdr] added Lion to Space Marines hero list` — the Lion was added to the menu.
- `[lion-cmdr] Lion selected` / `added Lion identifier to battle setup slot` —
  the selection reached the battle setup.
- `[lion-cmdr] unable to ...` — the Lion selection could not be applied or
  registered for a slot.
- `[lion-cmdr] ... skipping the Lion hero entry` — the game data did not match
  what the resolver expected; the warning gives the reason.

If something doesn't work, check that log.

## How it works (technical)

- Harmony postfix on `PlayerSlotViewModel.RefreshFactionHeroes` to add the Lion entry.
- Harmony prefix on `PlayerSlotViewModel.OnFactionHeroChanged` to skip the original handler for the injected Lion entry (whose index is outside the game's original list), call `GameSetupSlot.ChangeFactionHero`, and add the identifier to the associated battle setup slot. Other hero changes continue through the original handler.
- Adds a Lion production option to the selected Space Marines production provider and ensures the Chapter Keep's production UI has a view model backed by Lion's resolved UI metadata and the game's production callback.
- Writes the Lion identifier to the corresponding
  `BattleSetup.Slot.ChosenHeroIdentifiers`; the game's own `HeroSystem`
  registration consumes that list. The mod avoids modifying the actor's
  IL2CPP list because that setter's list becomes invalid during postfix
  execution.
- Inspects the game's loaded unit configuration for a unique Space Marine
  entry named **Lion El'Jonson**, then reads its current identifier and UI icon
  metadata before adding the dropdown entry.

## Limitations and known issues

- **Skirmish only.** The patch changes the faction hero list used by the
  skirmish party setup. Campaign missions and online/multiplayer modes are not
  covered and are untested.
- **Production panel.** The Lion option is intended for the Space Marines
  Chapter Keep when Lion is selected as the commander in skirmish. Other
  factions and production buildings are not covered.
- **Patch compatibility is best-effort.** The unit identifier and icon are
  resolved from the current game data instead of fixed strings. If a patch
  changes the unit's display identity, metadata layout, production APIs, or
  private UI hooks, the mod may safely skip the entry or need an update;
  compatibility with arbitrary future patches cannot be guaranteed.
- **Internal API.** It hooks a private UI method
  (`PlayerSlotViewModel.RefreshFactionHeroes`). Refactors in a patch can break
  or silently disable the mod.
- **Unofficial.** Requires BepInEx, so it modifies the game folder. Uninstall
  by deleting `BepInEx\plugins\LionCommander`.

## License

MIT — see [LICENSE](LICENSE). Unofficial fan modification; not affiliated with
Sega, Games Workshop, or the Dawn of War IV team. All game trademarks belong to
their respective owners.