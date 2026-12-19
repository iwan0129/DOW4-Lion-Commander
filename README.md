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

The existing `LionCommander-1.0.0.zip` release predates the Chapter Keep-only
behavior and still includes Lion as a commander. Build from current source to
use the behavior described here; no existing release asset has been replaced.

1. Build the plugin from current source (see "Building from source").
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
3. Start the battle with the normal commander selection.
4. Select the Space Marines Chapter Keep to find the Lion in its Production
   panel.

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

Run the isolated metadata-resolution and production-selection tests with
`dotnet test tests\LionCommander.Tests\LionCommander.Tests.csproj -c Release`.
GitHub Actions runs these tests on pushes to `main` and pull requests. The full
plugin build still requires the local game's BepInEx interop assemblies, which
are not included in this repository or available on standard hosted runners.

## Diagnostics

The plugin logs to `<...>\DawnOfWar4\BepInEx\LogOutput.log`:

- `[lion-cmdr] plugin loaded` — the plugin loaded.
- `[lion-cmdr] resolved Lion metadata` — the unit identifier and icon were
  found in the loaded game data.
- `[lion-cmdr] removed the Lion from a saved commander selection` — an old
  saved Lion commander selection was cleared.
- `[lion-cmdr] ... skipping the Lion production option` — the game data did not match
  what the resolver expected; the warning gives the reason.

If something doesn't work, check that log.

## How it works (technical)

- Removes Lion from the commander dropdown and clears the Lion identifier from
  a saved commander selection when the setup screen refreshes.
- Scopes production-provider lookup to the currently selected Space Marines
  Chapter Keep, using its runtime entity ID rather than commander selection.
- Adds the Lion production option and ensures the Chapter Keep's production UI
  has a view model backed by Lion's resolved UI metadata and the game's
  production callback.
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
- **Internal API.** It hooks a private UI method
  (`PlayerSlotViewModel.RefreshFactionHeroes`). Refactors in a patch can break
  or silently disable the mod.
- **Unofficial.** Requires BepInEx, so it modifies the game folder. Uninstall
  by deleting `BepInEx\plugins\LionCommander`.

## License

MIT — see [LICENSE](LICENSE). Unofficial fan modification; not affiliated with
Sega, Games Workshop, or the Dawn of War IV team. All game trademarks belong to
their respective owners.