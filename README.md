# Lion El'Jonson Commander — Warhammer 40,000: Dawn of War IV

A mod that makes **Lion El'Jonson** (Primarch of the Dark Angels, entity
`unit_spm_primarch_lion`) selectable as a **commander (hero)** for the
**Space Marines** faction in **skirmish** mode.

The mod is a BepInEx 6 (IL2CPP) plugin. It hooks
`PlayerSlotViewModel.RefreshFactionHeroes` (Harmony postfix) and appends the
Lion to the Space Marines available-heroes list, using the game's own icon
(`UnitCardSpriteAtlas$$Square_UnitCard_SPM_DA_Primarch`). Its
`OnFactionHeroChanged` prefix handles the injected Lion separately from the
game's original dropdown handler, then carries the selection through the
matching battle slot.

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
3. Open the commander dropdown — you will see the **Lion / Primarch**
   (identifier `unit_spm_primarch_lion`) with the Dark Angels Primarch icon.
4. Select him and start the battle — the Lion spawns as your hero/commander.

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

Run the isolated slot-selection tests with
`dotnet test tests\LionCommander.Tests\LionCommander.Tests.csproj -c Release`.
GitHub Actions runs these tests on pushes to `main` and pull requests. The full
plugin build still requires the local game's BepInEx interop assemblies, which
are not included in this repository or available on standard hosted runners.

## Diagnostics

The plugin logs to `<...>\DawnOfWar4\BepInEx\LogOutput.log`:

- `[lion-cmdr] plugin loaded` — the plugin loaded.
- `[lion-cmdr] added Lion to Space Marines hero list` — the Lion was added to the menu.
- `[lion-cmdr] unable to ...` — the Lion selection could not be applied or
  registered for a slot.

If something doesn't work, check that log.

## How it works (technical)

- Harmony postfix on `PlayerSlotViewModel.RefreshFactionHeroes` to add the Lion entry.
- Harmony prefix on `PlayerSlotViewModel.OnFactionHeroChanged` to skip the original handler for the injected Lion entry (whose index is outside the game's original list), call `GameSetupSlot.ChangeFactionHero`, and retain the selection by battle-slot ID. Other hero changes continue through the original handler.
- Writes the Lion identifier to the corresponding `BattleSetup.Slot.ChosenHeroIdentifiers` and `BattleSlotActor.ChosenHeroIdentifiers`; registers the Lion hero mapping only for slots where it was selected.
- Inspects `FactionHeroSetting.AvailableEntries`: if Space Marine entries
  (`unit_spm_*`) exist and `unit_spm_primarch_lion` is missing, it appends a new
  `KingArt.Ui.Public.MVVM.DropDownImageEntry` with the identifier as text and
  the icon atlas path.
- The identifier matches the game config asset
  `Assets/Configs/UnitConfigurations/SpaceMarines/unit_spm_primarch_lion.asset`.

## Limitations and known issues

- **Skirmish only.** The patch changes the faction hero list used by the
  skirmish party setup. Campaign missions and online/multiplayer modes are not
  covered and are untested.
- **Hard-coded identifiers.** The mod relies on the entity id
  `unit_spm_primarch_lion` and the icon path
  `UnitCardSpriteAtlas$$Square_UnitCard_SPM_DA_Primarch`. A game update that
  renames either one makes the entry invalid or invisible.
- **Internal API.** It hooks a private UI method
  (`PlayerSlotViewModel.RefreshFactionHeroes`). Refactors in a patch can break
  or silently disable the mod.
- **Unofficial.** Requires BepInEx, so it modifies the game folder. Uninstall
  by deleting `BepInEx\plugins\LionCommander`.

## License

MIT — see [LICENSE](LICENSE). Unofficial fan modification; not affiliated with
Sega, Games Workshop, or the Dawn of War IV team. All game trademarks belong to
their respective owners.